using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dteam.Taxonomy.Infrastructure.Migrations;

/// <inheritdoc />
public partial class InitialTaxonomy : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "tax");

        migrationBuilder.CreateTable(
            name: "equipment_classes",
            schema: "tax",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                class_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                manufacturer_standard = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_equipment_classes", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "uq_equipment_classes_class_name",
            schema: "tax",
            table: "equipment_classes",
            column: "class_name",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "equipment_classes",
            schema: "tax");
    }
}
