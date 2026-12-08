using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Club.Data.Migrations
{
    /// <inheritdoc />
    public partial class ContractRatesAndEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM slot s
                        LEFT JOIN resource r ON r.id = s.resource_id
                        WHERE s.facility_id IS NULL OR s.resource_id IS NULL
                           OR r.id IS NULL OR r.facility_id <> s.facility_id
                    ) THEN
                        RAISE EXCEPTION 'Cannot require slot facility and resource: resolve null or mismatched slot relationships first.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_slot_facility_facility_id",
                table: "slot");

            migrationBuilder.DropForeignKey(
                name: "fk_slot_resource_resource_id",
                table: "slot");

            migrationBuilder.DropIndex(
                name: "ix_slot_resource_id",
                table: "slot");

            migrationBuilder.AddColumn<int>(
                name: "contract_rate_id",
                table: "slot_contract",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "resource_id",
                table: "slot",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "facility_id",
                table: "slot",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "event_id",
                table: "slot",
                type: "integer",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_resource_id_facility_id",
                table: "resource",
                columns: new[] { "id", "facility_id" });

            migrationBuilder.CreateTable(
                name: "contract_rate",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    facility_id = table.Column<int>(type: "integer", nullable: false),
                    contract_id = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    default_price = table.Column<decimal>(type: "numeric", nullable: false),
                    validation_id = table.Column<int>(type: "integer", nullable: true),
                    can_pay_later = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contract_rate", x => x.id);
                    table.CheckConstraint("ck_contract_rate_default_price", "default_price >= 0");
                    table.ForeignKey(
                        name: "fk_contract_rate_contract_facility_contract_id_facility_id",
                        columns: x => new { x.contract_id, x.facility_id },
                        principalTable: "contract_facility",
                        principalColumns: new[] { "contract_id", "facility_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contract_rate_validation_validation_id",
                        column: x => x.validation_id,
                        principalTable: "validation",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "event",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    facility_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event", x => x.id);
                    table.UniqueConstraint("ak_event_id_facility_id", x => new { x.id, x.facility_id });
                    table.ForeignKey(
                        name: "fk_event_facility_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facility",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contract_rate_rule",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    contract_rate_id = table.Column<int>(type: "integer", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    price = table.Column<decimal>(type: "numeric", nullable: false),
                    weekday = table.Column<int>(type: "integer", nullable: true),
                    start_time_from = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    start_time_before = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contract_rate_rule", x => x.id);
                    table.CheckConstraint("ck_contract_rate_rule_conditions", "weekday IS NOT NULL OR start_time_from IS NOT NULL");
                    table.CheckConstraint("ck_contract_rate_rule_price", "price >= 0");
                    table.CheckConstraint("ck_contract_rate_rule_time", "(start_time_from IS NULL AND start_time_before IS NULL) OR (start_time_from IS NOT NULL AND start_time_before IS NOT NULL AND start_time_from < start_time_before)");
                    table.CheckConstraint("ck_contract_rate_rule_weekday", "weekday IS NULL OR weekday BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "fk_contract_rate_rule_contract_rate_contract_rate_id",
                        column: x => x.contract_rate_id,
                        principalTable: "contract_rate",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_slot_contract_contract_rate_id",
                table: "slot_contract",
                column: "contract_rate_id");

            migrationBuilder.CreateIndex(
                name: "ix_slot_event_id_facility_id",
                table: "slot",
                columns: new[] { "event_id", "facility_id" });

            migrationBuilder.CreateIndex(
                name: "ix_slot_resource_id_facility_id",
                table: "slot",
                columns: new[] { "resource_id", "facility_id" });

            migrationBuilder.CreateIndex(
                name: "ix_contract_rate_contract_id_facility_id",
                table: "contract_rate",
                columns: new[] { "contract_id", "facility_id" });

            migrationBuilder.CreateIndex(
                name: "ix_contract_rate_validation_id",
                table: "contract_rate",
                column: "validation_id");

            migrationBuilder.CreateIndex(
                name: "ix_contract_rate_rule_contract_rate_id_priority",
                table: "contract_rate_rule",
                columns: new[] { "contract_rate_id", "priority" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_event_facility_id",
                table: "event",
                column: "facility_id");

            migrationBuilder.AddForeignKey(
                name: "fk_slot_event_event_id_facility_id",
                table: "slot",
                columns: new[] { "event_id", "facility_id" },
                principalTable: "event",
                principalColumns: new[] { "id", "facility_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_slot_facility_facility_id",
                table: "slot",
                column: "facility_id",
                principalTable: "facility",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_slot_resource_resource_id_facility_id",
                table: "slot",
                columns: new[] { "resource_id", "facility_id" },
                principalTable: "resource",
                principalColumns: new[] { "id", "facility_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_slot_contract_contract_rate_contract_rate_id",
                table: "slot_contract",
                column: "contract_rate_id",
                principalTable: "contract_rate",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_slot_event_event_id_facility_id",
                table: "slot");

            migrationBuilder.DropForeignKey(
                name: "fk_slot_facility_facility_id",
                table: "slot");

            migrationBuilder.DropForeignKey(
                name: "fk_slot_resource_resource_id_facility_id",
                table: "slot");

            migrationBuilder.DropForeignKey(
                name: "fk_slot_contract_contract_rate_contract_rate_id",
                table: "slot_contract");

            migrationBuilder.DropTable(
                name: "contract_rate_rule");

            migrationBuilder.DropTable(
                name: "event");

            migrationBuilder.DropTable(
                name: "contract_rate");

            migrationBuilder.DropIndex(
                name: "ix_slot_contract_contract_rate_id",
                table: "slot_contract");

            migrationBuilder.DropIndex(
                name: "ix_slot_event_id_facility_id",
                table: "slot");

            migrationBuilder.DropIndex(
                name: "ix_slot_resource_id_facility_id",
                table: "slot");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_resource_id_facility_id",
                table: "resource");

            migrationBuilder.DropColumn(
                name: "contract_rate_id",
                table: "slot_contract");

            migrationBuilder.DropColumn(
                name: "event_id",
                table: "slot");

            migrationBuilder.AlterColumn<int>(
                name: "resource_id",
                table: "slot",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<int>(
                name: "facility_id",
                table: "slot",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.CreateIndex(
                name: "ix_slot_resource_id",
                table: "slot",
                column: "resource_id");

            migrationBuilder.AddForeignKey(
                name: "fk_slot_facility_facility_id",
                table: "slot",
                column: "facility_id",
                principalTable: "facility",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_slot_resource_resource_id",
                table: "slot",
                column: "resource_id",
                principalTable: "resource",
                principalColumn: "id");
        }
    }
}
