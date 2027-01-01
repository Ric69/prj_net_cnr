using System.ComponentModel.DataAnnotations;

namespace ProjetDeep5.Models;

/// <summary>
/// Référentiel KB Centreon / Hermès — table dbo."CENTREON_REFERENTIEL_KB" (PostgreSQL).
/// Toutes les colonnes sont en minuscules : le mapping vers les propriétés C# est
/// déclaré dans CentreonHermesDbContext.OnModelCreating.
/// </summary>
public class CentreonReferentielKb
{
    [Key]
    public long KBid { get; set; }

    public string? ItsmService { get; set; }
    public string? ItsmCi { get; set; }
    public string? ItsmMaterial { get; set; }
    public string? ItsmNv1Group { get; set; }
    public string? ItsmNv1Action { get; set; }
    public string? ItsmNv2Group { get; set; }
    public string? ItsmNv2Action { get; set; }
    public string? ItsmNv3Group { get; set; }
    public string? ItsmNv3Action { get; set; }
    public string? ItsmNv4Group { get; set; }
    public string? ItsmNv4Action { get; set; }
    public int? IsAvailabled { get; set; }
    public string? LastUpdated { get; set; }
    public string? UserName { get; set; }

    public int? HostId { get; set; }
    public int? ServiceId { get; set; }
    public string HostName { get; set; } = "";
    public string HostAlias { get; set; } = "";
    public int HostEnabled { get; set; }
    public string ServiceName { get; set; } = "";
    public int ServiceEnabled { get; set; }
    public string CheckInterval { get; set; } = "";
    public string RetryInterval { get; set; } = "";
    public string MaxCheckAttempts { get; set; } = "";
    public string Warning { get; set; } = "";
    public string Critical { get; set; } = "";

    /// <summary>Colonne rowversion (timestamp PostgreSQL) : jeton de concurrence optimiste.</summary>
    [Timestamp]
    public uint? RowVersion { get; set; } ///PGSQL
    ///public byte? RowVersion { get; set; } ///SQLSERVER
}
