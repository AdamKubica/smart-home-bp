using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace esp32webapp.Migrations
{
    /// <inheritdoc />
    public partial class IndexSensorReadings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SensorType",
                table: "SensorReadings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "NodeId",
                table: "SensorReadings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_SensorReadings_NodeId_SensorType_Timestamp",
                table: "SensorReadings",
                columns: new[] { "NodeId", "SensorType", "Timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SensorReadings_NodeId_SensorType_Timestamp",
                table: "SensorReadings");

            migrationBuilder.AlterColumn<string>(
                name: "SensorType",
                table: "SensorReadings",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<string>(
                name: "NodeId",
                table: "SensorReadings",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32);
        }
    }
}
