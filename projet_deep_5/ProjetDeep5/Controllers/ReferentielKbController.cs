using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjetDeep5.Data;
using ProjetDeep5.Models;

namespace ProjetDeep5.Controllers;

/// <summary>
/// API du référentiel KB Centreon.
/// Base : /api/referentiel-kb
/// </summary>
[ApiController]
[Route("api/referentiel-kb")]
public class ReferentielKbController : ControllerBase
{
    private readonly CentreonHermesDbContext _db;

    // Cache mémoire des listes (host_id, service_id, host_name, host_alias).
    // La table bouge peu : on garde les listes 5 minutes et on les recalcule
    // dès qu'une ligne est modifiée (voir InvalidateCache).
    private static readonly SemaphoreSlim _cacheLock = new(1, 1);
    private static DateTime _cacheAt = DateTime.MinValue;
    private static readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(5);
    private static List<OptionRow>? _optionRows;

    private sealed record OptionRow(int? HostId, int? ServiceId, string HostName, string HostAlias);

    private static void InvalidateCache()
    {
        _cacheAt = DateTime.MinValue;
        lock (_countLock) { _countCache.Clear(); }
    }

    public ReferentielKbController(CentreonHermesDbContext db) => _db = db;

    // ------------------------------------------------------------------
    // GET /api/referentiel-kb/options?hostId=&serviceId=&hostName=
    // Alimente les 4 listes déroulantes en cascade.
    // ------------------------------------------------------------------
    [HttpGet("options")]
    public async Task<IActionResult> GetOptions(
        [FromQuery] int? hostId,
        [FromQuery] int? serviceId,
        [FromQuery] string? hostName)
    {
        var rows = await GetOptionRowsAsync();

        // host_id : liste complète (premier niveau, jamais filtré)
        var hostIds = rows.Where(r => r.HostId != null)
                          .Select(r => r.HostId!.Value)
                          .Distinct().OrderBy(v => v).ToList();

        // niveaux suivants : filtrés par les sélections amont
        var filtered = rows.Where(r =>
               (hostId is null || r.HostId == hostId)
            && (serviceId is null || r.ServiceId == serviceId)
            && (string.IsNullOrWhiteSpace(hostName) || r.HostName == hostName))
            .ToList();

        var serviceIds = filtered.Where(r => r.ServiceId != null)
                                 .Select(r => r.ServiceId!.Value)
                                 .Distinct().OrderBy(v => v).ToList();

        var hostNames = filtered.Select(r => r.HostName)
                                .Where(v => v != "")
                                .Distinct().OrderBy(v => v).ToList();

        var hostAliases = filtered.Select(r => r.HostAlias)
                                  .Where(v => v != "")
                                  .Distinct().OrderBy(v => v).ToList();

        return Ok(new { hostIds, serviceIds, hostNames, hostAliases });
    }

    /// <summary>
    /// Charge (ou relit dans le cache) le jeu DISTINCT des 4 colonnes de filtre.
    /// Un seul passage sur la table, au lieu de 4 requêtes distinctes.
    /// </summary>
    private async Task<List<OptionRow>> GetOptionRowsAsync()
    {
        if (_optionRows is not null && DateTime.UtcNow - _cacheAt < _cacheTtl)
            return _optionRows;

        await _cacheLock.WaitAsync();
        try
        {
            if (_optionRows is not null && DateTime.UtcNow - _cacheAt < _cacheTtl)
                return _optionRows;

            _optionRows = await _db.CentreonReferentielKb.AsNoTracking()
                .Select(x => new OptionRow(x.HostId, x.ServiceId, x.HostName, x.HostAlias))
                .Distinct()
                .ToListAsync();
            _cacheAt = DateTime.UtcNow;
            return _optionRows;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    // ------------------------------------------------------------------
    // GET /api/referentiel-kb/data?page=1&size=25&sortField=KBid&sortDir=asc&...
    // Alimente Tabulator (pagination + tri côté serveur).
    // ------------------------------------------------------------------
    [HttpGet("data")]
    public async Task<IActionResult> GetData(
        [FromQuery] int page = 1,
        [FromQuery] int size = 25,
        [FromQuery] string? sortField = "KBid",
        [FromQuery] string? sortDir = "asc",
        [FromQuery] int? hostId = null,
        [FromQuery] int? serviceId = null,
        [FromQuery] string? hostName = null,
        [FromQuery] string? hostAlias = null,
        [FromQuery] string? filters = null)
    {
        size = size is < 1 or > 500 ? 25 : size;

        var q = BuildFilteredQuery(hostId, serviceId, hostName, hostAlias);

        // Filtres par colonne (en-têtes Tabulator) : "ItsmService~hotline|HostName~CNSW"
        q = ApplyColumnFilters(q, filters);

        // Le COUNT sur 14 000 lignes est la requête la plus coûteuse : on le met
        // en cache 30 s par jeu de filtres (clé = filtres concaténés).
        var countKey = $"{hostId}|{serviceId}|{hostName}|{hostAlias}|{filters}";
        var total = await GetCachedCountAsync(countKey, q);

        q = (sortField?.ToLowerInvariant(), sortDir?.ToLowerInvariant()) switch
        {
            ("host_id", "desc")    => q.OrderByDescending(x => x.HostId),
            ("host_id", _)         => q.OrderBy(x => x.HostId),
            ("service_id", "desc") => q.OrderByDescending(x => x.ServiceId),
            ("service_id", _)      => q.OrderBy(x => x.ServiceId),
            ("host_name", "desc")  => q.OrderByDescending(x => x.HostName),
            ("host_name", _)       => q.OrderBy(x => x.HostName),
            ("host_alias", "desc") => q.OrderByDescending(x => x.HostAlias),
            ("host_alias", _)      => q.OrderBy(x => x.HostAlias),
            ("service_name", "desc") => q.OrderByDescending(x => x.ServiceName),
            ("service_name", _)    => q.OrderBy(x => x.ServiceName),
            ("last_updated", "desc") => q.OrderByDescending(x => x.LastUpdated),
            ("last_updated", _)    => q.OrderBy(x => x.LastUpdated),
            (_, "desc")            => q.OrderByDescending(x => x.KBid),
            _                      => q.OrderBy(x => x.KBid),
        };

        var rows = await q
            .Skip((Math.Max(page, 1) - 1) * size)
            .Take(size)
            .Select(x => new KbRowDto
            {
                KBid = x.KBid,
                ItsmService = x.ItsmService,
                ItsmCi = x.ItsmCi,
                ItsmMaterial = x.ItsmMaterial,
                ItsmNv1Group = x.ItsmNv1Group,
                ItsmNv1Action = x.ItsmNv1Action,
                ItsmNv2Group = x.ItsmNv2Group,
                ItsmNv2Action = x.ItsmNv2Action,
                ItsmNv3Group = x.ItsmNv3Group,
                ItsmNv3Action = x.ItsmNv3Action,
                ItsmNv4Group = x.ItsmNv4Group,
                ItsmNv4Action = x.ItsmNv4Action,
                IsAvailabled = x.IsAvailabled,
                LastUpdated = x.LastUpdated,
                UserName = x.UserName,
                HostId = x.HostId,
                ServiceId = x.ServiceId,
                HostName = x.HostName,
                HostAlias = x.HostAlias,
                HostEnabled = x.HostEnabled,
                ServiceName = x.ServiceName,
                ServiceEnabled = x.ServiceEnabled,
                CheckInterval = x.CheckInterval,
                RetryInterval = x.RetryInterval,
                MaxCheckAttempts = x.MaxCheckAttempts,
                Warning = x.Warning,
                Critical = x.Critical
            })
            .ToListAsync();

        return Ok(new
        {
            total,
            last_page = (int)Math.Ceiling(total / (double)size),
            data = rows
        });
    }

    // ------------------------------------------------------------------
    // GET /api/referentiel-kb/all
    // Charge TOUTES les lignes (ou tout le sous-ensemble filtré par les listes)
    // en une seule réponse : le tableau est ensuite filtré côté client, sans
    // aucun aller-retour réseau.
    // ------------------------------------------------------------------
    [HttpGet("all")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? hostId = null,
        [FromQuery] int? serviceId = null,
        [FromQuery] string? hostName = null,
        [FromQuery] string? hostAlias = null)
    {
        var rows = await BuildFilteredQuery(hostId, serviceId, hostName, hostAlias)
            .OrderBy(x => x.KBid)
            .Select(x => new KbRowDto
            {
                KBid = x.KBid,
                ItsmService = x.ItsmService,
                ItsmCi = x.ItsmCi,
                ItsmMaterial = x.ItsmMaterial,
                ItsmNv1Group = x.ItsmNv1Group,
                ItsmNv1Action = x.ItsmNv1Action,
                ItsmNv2Group = x.ItsmNv2Group,
                ItsmNv2Action = x.ItsmNv2Action,
                ItsmNv3Group = x.ItsmNv3Group,
                ItsmNv3Action = x.ItsmNv3Action,
                ItsmNv4Group = x.ItsmNv4Group,
                ItsmNv4Action = x.ItsmNv4Action,
                IsAvailabled = x.IsAvailabled,
                LastUpdated = x.LastUpdated,
                UserName = x.UserName,
                HostId = x.HostId,
                ServiceId = x.ServiceId,
                HostName = x.HostName,
                HostAlias = x.HostAlias,
                HostEnabled = x.HostEnabled,
                ServiceName = x.ServiceName,
                ServiceEnabled = x.ServiceEnabled,
                CheckInterval = x.CheckInterval,
                RetryInterval = x.RetryInterval,
                MaxCheckAttempts = x.MaxCheckAttempts,
                Warning = x.Warning,
                Critical = x.Critical
            })
            .ToListAsync();

        return Ok(new { total = rows.Count, data = rows });
    }

    // ------------------------------------------------------------------
    // GET /api/referentiel-kb/row/123
    // ------------------------------------------------------------------
    [HttpGet("row/{id:long}")]
    public async Task<IActionResult> GetRow(long id)
    {
        var row = await _db.CentreonReferentielKb.AsNoTracking()
            .FirstOrDefaultAsync(x => x.KBid == id);

        if (row is null) return NotFound(new { error = "Ligne introuvable." });

        return Ok(new KbRowDto
        {
            KBid = row.KBid,
            ItsmService = row.ItsmService,
            ItsmCi = row.ItsmCi,
            ItsmMaterial = row.ItsmMaterial,
            ItsmNv1Group = row.ItsmNv1Group,
            ItsmNv1Action = row.ItsmNv1Action,
            ItsmNv2Group = row.ItsmNv2Group,
            ItsmNv2Action = row.ItsmNv2Action,
            ItsmNv3Group = row.ItsmNv3Group,
            ItsmNv3Action = row.ItsmNv3Action,
            ItsmNv4Group = row.ItsmNv4Group,
            ItsmNv4Action = row.ItsmNv4Action,
            IsAvailabled = row.IsAvailabled,
            LastUpdated = row.LastUpdated,
            UserName = row.UserName,
            HostId = row.HostId,
            ServiceId = row.ServiceId,
            HostName = row.HostName,
            HostAlias = row.HostAlias,
            HostEnabled = row.HostEnabled,
            ServiceName = row.ServiceName,
            ServiceEnabled = row.ServiceEnabled,
            CheckInterval = row.CheckInterval,
            RetryInterval = row.RetryInterval,
            MaxCheckAttempts = row.MaxCheckAttempts,
            Warning = row.Warning,
            Critical = row.Critical,
            RowVersion = row.RowVersion?.ToString()
        });
    }

    // ------------------------------------------------------------------
    // PUT /api/referentiel-kb/123
    // ------------------------------------------------------------------
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] KbUpdateDto dto)
    {
        if (dto is null) return BadRequest(new { error = "Corps de requête vide." });

        var row = await _db.CentreonReferentielKb.FirstOrDefaultAsync(x => x.KBid == id);
        if (row is null) return NotFound(new { error = "Ligne introuvable." });

        // Concurrence optimiste PostgreSQL : le jeton reçu est comparé à la valeur courante
        if (!string.IsNullOrWhiteSpace(dto.RowVersion) && uint.TryParse(dto.RowVersion, out var sentVersion))
        {
            if (row.RowVersion != sentVersion)
                return Conflict(new { error = "La ligne a été modifiée par un autre utilisateur. Rechargez-la." });
        }

        row.ItsmService = dto.ItsmService;
        row.ItsmCi = dto.ItsmCi;
        row.ItsmMaterial = dto.ItsmMaterial;
        row.ItsmNv1Group = dto.ItsmNv1Group;
        row.ItsmNv1Action = dto.ItsmNv1Action;
        row.ItsmNv2Group = dto.ItsmNv2Group;
        row.ItsmNv2Action = dto.ItsmNv2Action;
        row.ItsmNv3Group = dto.ItsmNv3Group;
        row.ItsmNv3Action = dto.ItsmNv3Action;
        row.ItsmNv4Group = dto.ItsmNv4Group;
        row.ItsmNv4Action = dto.ItsmNv4Action;
        row.IsAvailabled = dto.IsAvailabled;
        row.LastUpdated = DateTime.Now.ToString("yyyy-MM-dd");
        row.UserName = string.IsNullOrWhiteSpace(dto.UserName)
            ? (User.Identity?.Name ?? "inconnu")
            : dto.UserName;

        row.HostId = dto.HostId;
        row.ServiceId = dto.ServiceId;
        row.HostName = dto.HostName ?? "";
        row.HostAlias = dto.HostAlias ?? "";
        row.HostEnabled = dto.HostEnabled;
        row.ServiceName = dto.ServiceName ?? "";
        row.ServiceEnabled = dto.ServiceEnabled;
        row.CheckInterval = dto.CheckInterval ?? "";
        row.RetryInterval = dto.RetryInterval ?? "";
        row.MaxCheckAttempts = dto.MaxCheckAttempts ?? "";
        row.Warning = dto.Warning ?? "";
        row.Critical = dto.Critical ?? "";

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "La ligne a été modifiée par un autre utilisateur. Rechargez-la." });
        }

        InvalidateCache();

        return Ok(new
        {
            ok = true,
            lastUpdated = row.LastUpdated,
            userName = row.UserName,
            rowVersion = row.RowVersion?.ToString()
        });
    }

    // ------------------------------------------------------------------
    // GET /api/referentiel-kb/export?hostId=&serviceId=&hostName=&hostAlias=
    // Export CSV (séparateur ;) de TOUTES les lignes filtrées.
    // ------------------------------------------------------------------
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] int? hostId = null,
        [FromQuery] int? serviceId = null,
        [FromQuery] string? hostName = null,
        [FromQuery] string? hostAlias = null,
        [FromQuery] string? filters = null)
    {
        var rows = await ApplyColumnFilters(
                BuildFilteredQuery(hostId, serviceId, hostName, hostAlias), filters)
            .OrderBy(x => x.KBid)
            .Select(x => new KbRowDto
            {
                KBid = x.KBid,
                ItsmService = x.ItsmService,
                ItsmCi = x.ItsmCi,
                ItsmMaterial = x.ItsmMaterial,
                ItsmNv1Group = x.ItsmNv1Group,
                ItsmNv1Action = x.ItsmNv1Action,
                ItsmNv2Group = x.ItsmNv2Group,
                ItsmNv2Action = x.ItsmNv2Action,
                ItsmNv3Group = x.ItsmNv3Group,
                ItsmNv3Action = x.ItsmNv3Action,
                ItsmNv4Group = x.ItsmNv4Group,
                ItsmNv4Action = x.ItsmNv4Action,
                IsAvailabled = x.IsAvailabled,
                LastUpdated = x.LastUpdated,
                UserName = x.UserName,
                HostId = x.HostId,
                ServiceId = x.ServiceId,
                HostName = x.HostName,
                HostAlias = x.HostAlias,
                HostEnabled = x.HostEnabled,
                ServiceName = x.ServiceName,
                ServiceEnabled = x.ServiceEnabled,
                CheckInterval = x.CheckInterval,
                RetryInterval = x.RetryInterval,
                MaxCheckAttempts = x.MaxCheckAttempts,
                Warning = x.Warning,
                Critical = x.Critical
            })
            .ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("KBid;itsm_service;itsm_ci;itsm_material;itsm_nv1_group;itsm_nv1_action;" +
                      "itsm_nv2_group;itsm_nv2_action;itsm_nv3_group;itsm_nv3_action;" +
                      "itsm_nv4_group;itsm_nv4_action;is_availabled;last_updated;username;" +
                      "host_id;service_id;host_name;host_alias;host_enabled;service_name;" +
                      "service_enabled;check_interval;retry_interval;max_check_attempts;warning;critical");

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(";",
                Cs(r.KBid), Cs(r.ItsmService), Cs(r.ItsmCi), Cs(r.ItsmMaterial),
                Cs(r.ItsmNv1Group), Cs(r.ItsmNv1Action), Cs(r.ItsmNv2Group), Cs(r.ItsmNv2Action),
                Cs(r.ItsmNv3Group), Cs(r.ItsmNv3Action), Cs(r.ItsmNv4Group), Cs(r.ItsmNv4Action),
                Cs(r.IsAvailabled), Cs(r.LastUpdated), Cs(r.UserName),
                Cs(r.HostId), Cs(r.ServiceId), Cs(r.HostName), Cs(r.HostAlias),
                Cs(r.HostEnabled), Cs(r.ServiceName), Cs(r.ServiceEnabled),
                Cs(r.CheckInterval), Cs(r.RetryInterval), Cs(r.MaxCheckAttempts),
                Cs(r.Warning), Cs(r.Critical)));
        }

        static string Cs(object? v) => v is null
            ? ""
            : "\"" + v.ToString()!.Replace("\"", "\"\"") + "\"";

        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();

        return File(bytes, "text/csv",
            $"CENTREON_REFERENTIEL_KB_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }

    // ------------------------------------------------------------------
    private static readonly Dictionary<string, (int Total, DateTime At)> _countCache = new();
    private static readonly TimeSpan _countTtl = TimeSpan.FromSeconds(30);
    private static readonly object _countLock = new();

    private async Task<int> GetCachedCountAsync(string key, IQueryable<CentreonReferentielKb> q)
    {
        lock (_countLock)
        {
            if (_countCache.TryGetValue(key, out var hit) && DateTime.UtcNow - hit.At < _countTtl)
                return hit.Total;
        }

        var total = await q.CountAsync();

        lock (_countLock)
        {
            _countCache[key] = (total, DateTime.UtcNow);
        }
        return total;
    }

    /// <summary>
    /// Applique les filtres saisis dans les en-têtes de colonnes.
    /// Format : "Champ~valeur|Champ2~valeur2" — la comparaison est un « contient »
    /// insensible à la casse (ILIKE côté PostgreSQL).
    /// </summary>
    private static IQueryable<CentreonReferentielKb> ApplyColumnFilters(
        IQueryable<CentreonReferentielKb> q, string? filters)
    {
        if (string.IsNullOrWhiteSpace(filters)) return q;

        foreach (var part in filters.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = part.IndexOf('~');
            if (i <= 0) continue;

            var field = part[..i].Trim();
            var value = part[(i + 1)..].Trim();
            if (value.Length == 0) continue;

            switch (field)
            {
                case "HostId":
                    if (int.TryParse(value, out var hid)) q = q.Where(x => x.HostId == hid);
                    break;
                case "ServiceId":
                    if (int.TryParse(value, out var sid)) q = q.Where(x => x.ServiceId == sid);
                    break;
                case "HostName":      q = q.Where(x => x.HostName!.ToLower().Contains(value.ToLower())); break;
                case "HostAlias":     q = q.Where(x => x.HostAlias!.ToLower().Contains(value.ToLower())); break;
                case "ServiceName":   q = q.Where(x => x.ServiceName!.ToLower().Contains(value.ToLower())); break;
                case "ItsmService":   q = q.Where(x => x.ItsmService != null && x.ItsmService.ToLower().Contains(value.ToLower())); break;
                case "ItsmCi":        q = q.Where(x => x.ItsmCi != null && x.ItsmCi.ToLower().Contains(value.ToLower())); break;
                case "ItsmMaterial":  q = q.Where(x => x.ItsmMaterial != null && x.ItsmMaterial.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv1Group":  q = q.Where(x => x.ItsmNv1Group != null && x.ItsmNv1Group.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv1Action": q = q.Where(x => x.ItsmNv1Action != null && x.ItsmNv1Action.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv2Group":  q = q.Where(x => x.ItsmNv2Group != null && x.ItsmNv2Group.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv2Action": q = q.Where(x => x.ItsmNv2Action != null && x.ItsmNv2Action.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv3Group":  q = q.Where(x => x.ItsmNv3Group != null && x.ItsmNv3Group.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv3Action": q = q.Where(x => x.ItsmNv3Action != null && x.ItsmNv3Action.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv4Group":  q = q.Where(x => x.ItsmNv4Group != null && x.ItsmNv4Group.ToLower().Contains(value.ToLower())); break;
                case "ItsmNv4Action": q = q.Where(x => x.ItsmNv4Action != null && x.ItsmNv4Action.ToLower().Contains(value.ToLower())); break;
                case "CheckInterval": q = q.Where(x => x.CheckInterval.ToLower().Contains(value.ToLower())); break;
                case "RetryInterval": q = q.Where(x => x.RetryInterval.ToLower().Contains(value.ToLower())); break;
                case "MaxCheckAttempts": q = q.Where(x => x.MaxCheckAttempts.ToLower().Contains(value.ToLower())); break;
                case "Warning":       q = q.Where(x => x.Warning.ToLower().Contains(value.ToLower())); break;
                case "Critical":      q = q.Where(x => x.Critical.ToLower().Contains(value.ToLower())); break;
                case "UserName":      q = q.Where(x => x.UserName != null && x.UserName.ToLower().Contains(value.ToLower())); break;
                case "LastUpdated":   q = q.Where(x => x.LastUpdated != null && x.LastUpdated.ToLower().Contains(value.ToLower())); break;
            }
        }

        return q;
    }

    private IQueryable<CentreonReferentielKb> BuildFilteredQuery(
        int? hostId, int? serviceId, string? hostName, string? hostAlias)
    {
        var q = _db.CentreonReferentielKb.AsNoTracking().AsQueryable();

        if (hostId is not null) q = q.Where(x => x.HostId == hostId);
        if (serviceId is not null) q = q.Where(x => x.ServiceId == serviceId);
        if (!string.IsNullOrWhiteSpace(hostName)) q = q.Where(x => x.HostName == hostName);
        if (!string.IsNullOrWhiteSpace(hostAlias)) q = q.Where(x => x.HostAlias == hostAlias);

        return q;
    }
}
