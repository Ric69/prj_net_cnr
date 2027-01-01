using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjetDT.Data;
using ProjetDT.Models;

namespace ProjetDT.Controllers;

/// <summary>
/// API du référentiel KB Centreon.
/// Base : /api/referentiel-kb
/// </summary>
[ApiController]
[Route("api/referentiel-kb")]
public class ReferentielKbController : ControllerBase
{
    private readonly CentreonHermesDbContext _db;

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
        var q = _db.CentreonReferentielKb.AsNoTracking().AsQueryable();

        if (hostId is not null) q = q.Where(x => x.HostId == hostId);
        if (serviceId is not null) q = q.Where(x => x.ServiceId == serviceId);
        if (!string.IsNullOrWhiteSpace(hostName)) q = q.Where(x => x.HostName == hostName);

        // host_id : toujours la liste complète (premier niveau)
        var hostIds = await _db.CentreonReferentielKb.AsNoTracking()
            .Where(x => x.HostId != null)
            .Select(x => x.HostId!.Value)
            .Distinct().OrderBy(v => v)
            .ToListAsync();

        // les 3 niveaux suivants sont filtrés par les sélections amont
        var serviceIds = await q.Where(x => x.ServiceId != null)
            .Select(x => x.ServiceId!.Value)
            .Distinct().OrderBy(v => v)
            .ToListAsync();

        var hostNames = await q.Select(x => x.HostName)
            .Where(v => v != "")
            .Distinct().OrderBy(v => v)
            .ToListAsync();

        var hostAliases = await q.Select(x => x.HostAlias)
            .Where(v => v != "")
            .Distinct().OrderBy(v => v)
            .ToListAsync();

        return Ok(new { hostIds, serviceIds, hostNames, hostAliases });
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
        [FromQuery] string? hostAlias = null)
    {
        size = size is < 1 or > 500 ? 25 : size;

        var q = BuildFilteredQuery(hostId, serviceId, hostName, hostAlias);

        var total = await q.CountAsync();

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
    // Toutes les lignes en une seule réponse : le tableau est chargé une
    // fois, puis filtré côté client (aucun aller-retour réseau).
    // ------------------------------------------------------------------
    [HttpGet("all")]
    public async Task<IActionResult> GetAll()
    {
        var rows = await _db.CentreonReferentielKb.AsNoTracking()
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
