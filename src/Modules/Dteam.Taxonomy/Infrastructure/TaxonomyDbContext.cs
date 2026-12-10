using Dteam.Taxonomy.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dteam.Taxonomy.Infrastructure;

internal sealed class TaxonomyDbContext(DbContextOptions<TaxonomyDbContext> options) : DbContext(options)
{
    public DbSet<EquipmentClass> EquipmentClasses => Set<EquipmentClass>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("tax");
        modelBuilder.ApplyConfiguration(new EquipmentClassConfiguration());
    }
}

internal sealed class EquipmentClassConfiguration : IEntityTypeConfiguration<EquipmentClass>
{
    public void Configure(EntityTypeBuilder<EquipmentClass> builder)
    {
        builder.ToTable("equipment_classes", "tax");

        builder.HasKey(e => e.Id)
            .HasName("pk_equipment_classes");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("uuidv7()")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.ClassName)
            .HasColumnName("class_name")
            .HasMaxLength(EquipmentClass.ClassNameMaxLength)
            .IsRequired();

        builder.HasIndex(e => e.ClassName)
            .IsUnique()
            .HasDatabaseName("uq_equipment_classes_class_name");

        builder.Property(e => e.Description)
            .HasColumnName("description")
            .HasMaxLength(EquipmentClass.DescriptionMaxLength);

        builder.Property(e => e.ManufacturerStandard)
            .HasColumnName("manufacturer_standard")
            .HasMaxLength(EquipmentClass.ManufacturerStandardMaxLength);
    }
}
