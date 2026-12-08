using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metro.Infrastructure.PostgreSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddCoreTransitDomainAndOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Disruption",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Scope = table.Column<int>(type: "integer", nullable: false),
                    TargetLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetTripTemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DelayMinutes = table.Column<int>(type: "integer", nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Disruption", x => x.Id);
                    table.CheckConstraint("CK_Disruption_DelayMinutes", "\"DelayMinutes\" IS NULL OR \"DelayMinutes\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "Line",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DefaultCapacity = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Line", x => x.Id);
                    table.CheckConstraint("CK_Line_DefaultCapacity", "\"DefaultCapacity\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SchemaVersion = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RetryCount = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stop", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketType",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    ValidityDurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    ConditionsOfUse = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PermittedJourneys = table.Column<int>(type: "integer", nullable: true),
                    IsOnSale = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketType", x => x.Id);
                    table.CheckConstraint("CK_TicketType_PermittedJourneys", "\"PermittedJourneys\" IS NULL OR \"PermittedJourneys\" > 0");
                    table.CheckConstraint("CK_TicketType_Price", "\"Price\" > 0");
                    table.CheckConstraint("CK_TicketType_ValidityDurationMinutes", "\"ValidityDurationMinutes\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "TripOccupancy",
                columns: table => new
                {
                    TripTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    TripDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OccupancyCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TripOccupancy", x => new { x.TripTemplateId, x.TripDate });
                    table.CheckConstraint("CK_TripOccupancy_Count", "\"OccupancyCount\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ValidationAttemptLog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedTripTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    TripDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AttemptedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Accepted = table.Column<bool>(type: "boolean", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    TicketTypeIdSnapshot = table.Column<Guid>(type: "uuid", nullable: true),
                    LineIdSnapshot = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValidationAttemptLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Schedule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceDayType = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Schedule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Schedule_Line_LineId",
                        column: x => x.LineId,
                        principalTable: "Line",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DisruptionAffectedStop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DisruptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StopId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisruptionAffectedStop", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DisruptionAffectedStop_Disruption_DisruptionId",
                        column: x => x.DisruptionId,
                        principalTable: "Disruption",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DisruptionAffectedStop_Stop_StopId",
                        column: x => x.StopId,
                        principalTable: "Stop",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LineStop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LineId = table.Column<Guid>(type: "uuid", nullable: false),
                    StopId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderIndex = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LineStop", x => x.Id);
                    table.CheckConstraint("CK_LineStop_OrderIndex", "\"OrderIndex\" >= 1");
                    table.ForeignKey(
                        name: "FK_LineStop_Line_LineId",
                        column: x => x.LineId,
                        principalTable: "Line",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LineStop_Stop_StopId",
                        column: x => x.StopId,
                        principalTable: "Stop",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Ticket",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TypeNameSnapshot = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PriceSnapshot = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    ConditionsOfUseSnapshot = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ValidityDurationMinutesSnapshot = table.Column<int>(type: "integer", nullable: false),
                    PermittedJourneysSnapshot = table.Column<int>(type: "integer", nullable: true),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    RemainingJourneys = table.Column<int>(type: "integer", nullable: true),
                    PurchasedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ActivatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ValidFromUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PersistedState = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ticket", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ticket_TicketType_TicketTypeId",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ticket_User_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledTripTemplate",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapacityOverride = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledTripTemplate", x => x.Id);
                    table.CheckConstraint("CK_ScheduledTripTemplate_CapacityOverride", "\"CapacityOverride\" IS NULL OR \"CapacityOverride\" > 0");
                    table.ForeignKey(
                        name: "FK_ScheduledTripTemplate_Line_LineId",
                        column: x => x.LineId,
                        principalTable: "Line",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledTripTemplate_Schedule_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "Schedule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ValidationRecord",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    TripTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    TripDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LineIdSnapshot = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeIdSnapshot = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValidationRecord", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ValidationRecord_Ticket_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Ticket",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TripStopTime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TripTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    StopId = table.Column<Guid>(type: "uuid", nullable: false),
                    StopOrder = table.Column<int>(type: "integer", nullable: false),
                    ExpectedTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TripStopTime", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TripStopTime_ScheduledTripTemplate_TripTemplateId",
                        column: x => x.TripTemplateId,
                        principalTable: "ScheduledTripTemplate",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TripStopTime_Stop_StopId",
                        column: x => x.StopId,
                        principalTable: "Stop",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Disruption_Status_Window",
                table: "Disruption",
                columns: new[] { "Status", "StartsAtUtc", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DisruptionAffectedStop_StopId",
                table: "DisruptionAffectedStop",
                column: "StopId");

            migrationBuilder.CreateIndex(
                name: "UX_DisruptionAffectedStop_Disruption_Stop",
                table: "DisruptionAffectedStop",
                columns: new[] { "DisruptionId", "StopId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Line_Code",
                table: "Line",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LineStop_StopId",
                table: "LineStop",
                column: "StopId");

            migrationBuilder.CreateIndex(
                name: "UX_LineStop_Line_Order",
                table: "LineStop",
                columns: new[] { "LineId", "OrderIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_LineStop_Line_Stop",
                table: "LineStop",
                columns: new[] { "LineId", "StopId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_Unpublished",
                table: "OutboxMessage",
                columns: new[] { "PublishedAtUtc", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_OutboxMessage_MessageId",
                table: "OutboxMessage",
                column: "MessageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Schedule_Line_Day_Effective",
                table: "Schedule",
                columns: new[] { "LineId", "ServiceDayType", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledTripTemplate_LineId",
                table: "ScheduledTripTemplate",
                column: "LineId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledTripTemplate_ScheduleId",
                table: "ScheduledTripTemplate",
                column: "ScheduleId");

            migrationBuilder.CreateIndex(
                name: "UX_Stop_Code",
                table: "Stop",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ticket_Owner_PurchasedAt",
                table: "Ticket",
                columns: new[] { "OwnerUserId", "PurchasedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Ticket_TicketTypeId",
                table: "Ticket",
                column: "TicketTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_Ticket_Owner_IdempotencyKey",
                table: "Ticket",
                columns: new[] { "OwnerUserId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TripStopTime_StopId",
                table: "TripStopTime",
                column: "StopId");

            migrationBuilder.CreateIndex(
                name: "UX_TripStopTime_Trip_Order",
                table: "TripStopTime",
                columns: new[] { "TripTemplateId", "StopOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ValidationAttemptLog_Report",
                table: "ValidationAttemptLog",
                columns: new[] { "AttemptedAtUtc", "LineIdSnapshot", "TicketTypeIdSnapshot" });

            migrationBuilder.CreateIndex(
                name: "UX_Validation_Ticket_Trip_Date",
                table: "ValidationRecord",
                columns: new[] { "TicketId", "TripTemplateId", "TripDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DisruptionAffectedStop");

            migrationBuilder.DropTable(
                name: "LineStop");

            migrationBuilder.DropTable(
                name: "OutboxMessage");

            migrationBuilder.DropTable(
                name: "TripOccupancy");

            migrationBuilder.DropTable(
                name: "TripStopTime");

            migrationBuilder.DropTable(
                name: "ValidationAttemptLog");

            migrationBuilder.DropTable(
                name: "ValidationRecord");

            migrationBuilder.DropTable(
                name: "Disruption");

            migrationBuilder.DropTable(
                name: "ScheduledTripTemplate");

            migrationBuilder.DropTable(
                name: "Stop");

            migrationBuilder.DropTable(
                name: "Ticket");

            migrationBuilder.DropTable(
                name: "Schedule");

            migrationBuilder.DropTable(
                name: "TicketType");

            migrationBuilder.DropTable(
                name: "Line");
        }
    }
}
