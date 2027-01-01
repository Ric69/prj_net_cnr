namespace ProjetDeep5.Controllers;

/// <summary>Ligne du référentiel KB renvoyée par l'API.</summary>
public class KbRowDto
{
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
    public string? RowVersion { get; set; }
}

/// <summary>Payload de mise à jour d'une ligne (PUT /api/referentiel-kb/{id}).</summary>
public class KbUpdateDto
{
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
    public string? UserName { get; set; }
    public int? HostId { get; set; }
    public int? ServiceId { get; set; }
    public string? HostName { get; set; }
    public string? HostAlias { get; set; }
    public int HostEnabled { get; set; }
    public string? ServiceName { get; set; }
    public int ServiceEnabled { get; set; }
    public string? CheckInterval { get; set; }
    public string? RetryInterval { get; set; }
    public string? MaxCheckAttempts { get; set; }
    public string? Warning { get; set; }
    public string? Critical { get; set; }
    public string? RowVersion { get; set; }
}
