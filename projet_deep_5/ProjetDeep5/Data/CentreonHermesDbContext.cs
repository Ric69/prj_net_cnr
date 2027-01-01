using Microsoft.EntityFrameworkCore;
using ProjetDeep5.Models;

namespace ProjetDeep5.Data;

public sealed class CentreonHermesDbContext(DbContextOptions<CentreonHermesDbContext> options)
    : DbContext(options)
{
    public DbSet<CentreonReferentielKb> CentreonReferentielKb => Set<CentreonReferentielKb>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<CentreonReferentielKb>(e =>
        {
            // PostgreSQL : la table est dans le schéma "dbo", colonnes en minuscules
            e.ToTable("CENTREON_REFERENTIEL_KB", "dbo");
            e.HasKey(x => x.KBid);

            e.Property(x => x.KBid).HasColumnName("kbid").ValueGeneratedOnAdd();

            e.Property(x => x.ItsmService).HasColumnName("itsm_service");
            e.Property(x => x.ItsmCi).HasColumnName("itsm_ci");
            e.Property(x => x.ItsmMaterial).HasColumnName("itsm_material");
            e.Property(x => x.ItsmNv1Group).HasColumnName("itsm_nv1_group");
            e.Property(x => x.ItsmNv1Action).HasColumnName("itsm_nv1_action");
            e.Property(x => x.ItsmNv2Group).HasColumnName("itsm_nv2_group");
            e.Property(x => x.ItsmNv2Action).HasColumnName("itsm_nv2_action");
            e.Property(x => x.ItsmNv3Group).HasColumnName("itsm_nv3_group");
            e.Property(x => x.ItsmNv3Action).HasColumnName("itsm_nv3_action");
            e.Property(x => x.ItsmNv4Group).HasColumnName("itsm_nv4_group");
            e.Property(x => x.ItsmNv4Action).HasColumnName("itsm_nv4_action");
            e.Property(x => x.IsAvailabled).HasColumnName("is_availabled");
            e.Property(x => x.LastUpdated).HasColumnName("last_updated");
            e.Property(x => x.UserName).HasColumnName("username");

            e.Property(x => x.HostId).HasColumnName("host_id");
            e.Property(x => x.ServiceId).HasColumnName("service_id");
            e.Property(x => x.HostName).HasColumnName("host_name");
            e.Property(x => x.HostAlias).HasColumnName("host_alias");
            e.Property(x => x.HostEnabled).HasColumnName("host_enabled");
            e.Property(x => x.ServiceName).HasColumnName("service_name");
            e.Property(x => x.ServiceEnabled).HasColumnName("service_enabled");
            e.Property(x => x.CheckInterval).HasColumnName("check_interval").HasMaxLength(50);
            e.Property(x => x.RetryInterval).HasColumnName("retry_interval").HasMaxLength(50);
            e.Property(x => x.MaxCheckAttempts).HasColumnName("max_check_attempts").HasMaxLength(50);
            e.Property(x => x.Warning).HasColumnName("warning");
            e.Property(x => x.Critical).HasColumnName("critical");

            // PostgreSQL : la colonne "rowversion" est de type timestamp (xmin système).
            // Elle sert de jeton de concurrence optimiste (valeur lue/écrite par PostgreSQL).
            e.Property(x => x.RowVersion).HasColumnName("rowversion").IsRowVersion();
        });
    }
}
