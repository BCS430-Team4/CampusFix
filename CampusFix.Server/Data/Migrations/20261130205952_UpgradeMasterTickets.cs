using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusFix.Server.Data.Migrations;

/// <inheritdoc />
public partial class _20261130205952_UpgradeMasterTickets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Locations",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150);

        migrationBuilder.AlterColumn<decimal>(
            name: "Longitude",
            table: "Locations",
            type: "numeric(9,6)",
            precision: 9,
            scale: 6,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(9,6)",
            oldPrecision: 9,
            oldScale: 6);

        migrationBuilder.AlterColumn<decimal>(
            name: "Latitude",
            table: "Locations",
            type: "numeric(9,6)",
            precision: 9,
            scale: 6,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(9,6)",
            oldPrecision: 9,
            oldScale: 6);

        migrationBuilder.AlterColumn<string>(
            name: "Title",
            table: "Issues",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(250)",
            oldMaxLength: 250);

        migrationBuilder.AlterColumn<string>(
            name: "SpecificLocationDetails",
            table: "Issues",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(250)",
            oldMaxLength: 250,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Asset",
            table: "Issues",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200,
            oldNullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CurrentTechnicianId",
            table: "Issues",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Latitude",
            table: "Issues",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Longitude",
            table: "Issues",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FileName",
            table: "IssuePhotos",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AuthorRole",
            table: "Comments",
            type: "text",
            nullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Categories",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150);

        migrationBuilder.CreateIndex(
            name: "IX_Issues_CurrentTechnicianId",
            table: "Issues",
            column: "CurrentTechnicianId");

        migrationBuilder.AddForeignKey(
            name: "FK_Issues_AspNetUsers_CurrentTechnicianId",
            table: "Issues",
            column: "CurrentTechnicianId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        // Databases already using Issues have a historical assignment log but no current assignee column.
        migrationBuilder.Sql("""
            UPDATE "Issues" i SET "CurrentTechnicianId" = a."TechnicianId"
            FROM (
                SELECT DISTINCT ON ("IssueId") "IssueId", "TechnicianId"
                FROM "Assignments"
                ORDER BY "IssueId", "AssignedAt" DESC, "Id" DESC
            ) a
            WHERE i."Id" = a."IssueId";
            """);

        migrationBuilder.Sql("""
            INSERT INTO "Departments" ("Name", "Description") VALUES
                ('General', 'General campus inquiries and uncategorized requests.'),
                ('Administration', 'Campus administration and executive offices.'),
                ('Arts and Sciences', 'School of Arts and Sciences.'),
                ('Math', 'Department of Mathematics.'),
                ('Physics', 'Department of Physics.'),
                ('Engineering', 'School of Engineering Technology.'),
                ('Computer Science', 'Department of Computer Systems and Computer Science.'),
                ('Visual Communications', 'Department of Visual Communications.'),
                ('Dental', 'Department of Dental Hygiene.'),
                ('Psychology', 'Department of Psychology.'),
                ('Library', 'Greenley Library services and facilities.'),
                ('Information Technology', 'Campus IT, audiovisual, and network support.'),
                ('Facilities & Maintenance', 'Building maintenance, electrical, plumbing, HVAC, and custodial.'),
                ('Campus Safety', 'University Police and campus safety.')
            ON CONFLICT ("Name") DO NOTHING;

            INSERT INTO "Locations" ("Name", "BuildingCode", "Latitude", "Longitude") VALUES
                ('Horton Hall', 'HORT', 40.751800, -73.429200),
                ('Lupton Hall', 'LUPT', 40.750924, -73.431257),
                ('Whitman Hall', 'WHIT', 40.752400, -73.429800),
                ('Gleeson Hall', 'GLEE', 40.753014, -73.428614),
                ('Greenley Hall', 'GREE', 40.751500, -73.428200),
                ('Hale Hall', 'HALE', 40.752900, -73.427500),
                ('Nold Hall', 'NOLD', 40.748869, -73.431546),
                ('Roosevelt Hall', 'ROOS', 40.750543, -73.429712),
                ('Colleran Hall', 'COLL', 40.753400, -73.430400)
            ON CONFLICT ("Name") DO NOTHING;

            INSERT INTO "Categories" ("Name", "Description", "DefaultDepartmentId")
            SELECT c.name, c.description, d."Id"
            FROM (VALUES
                ('IT / Tech', 'Projectors, Wi-Fi, classroom computers, and AV equipment.', 'Information Technology'),
                ('Electrical', 'Lighting, outlets, switches, and power issues.', 'Facilities & Maintenance'),
                ('Plumbing', 'Leaks, sinks, restrooms, and water fountains.', 'Facilities & Maintenance'),
                ('HVAC', 'Heating, cooling, ventilation, and thermostat issues.', 'Facilities & Maintenance'),
                ('Furniture', 'Desks, chairs, doors, locks, and fixtures.', 'Facilities & Maintenance'),
                ('Cleaning', 'Spills, trash, and custodial requests.', 'Facilities & Maintenance'),
                ('Safety', 'Hazards, emergency lighting, and security concerns.', 'Campus Safety'),
                ('Other', 'General issues not covered by other categories.', 'General')
            ) AS c(name, description, department)
            JOIN "Departments" d ON d."Name" = c.department
            ON CONFLICT ("Name") DO NOTHING;
            """);

        // Master created CF numbers from TicketNumberSeq. Preserve their numeric identities and
        // keep the original tables as an archive of the source values, including free-form labels.
        migrationBuilder.Sql("""
            DO $import$
            DECLARE
                unknown_reporter text := gen_random_uuid()::text;
                next_issue bigint;
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114074804_Init') THEN
                    RETURN;
                END IF;

                -- Old clients must stop writing before cutover. Lock both sources for one consistent import.
                LOCK TABLE "Tickets", "TicketComments" IN SHARE MODE;

                INSERT INTO "Categories" ("Name", "DefaultDepartmentId")
                SELECT DISTINCT t."Category", d."Id"
                FROM "Tickets" t CROSS JOIN "Departments" d
                WHERE d."Name" = 'General'
                ON CONFLICT ("Name") DO NOTHING;

                INSERT INTO "Locations" ("Name", "BuildingCode")
                SELECT DISTINCT "Building", '' FROM "Tickets"
                WHERE "Building" <> '' AND "Building" <> 'Not specified'
                ON CONFLICT ("Name") DO NOTHING;

                -- Legacy authors and assignees were display strings. Never associate a name with a
                -- login or grant privileges. Archive identities have no username, email or credentials.
                CREATE TEMP TABLE legacy_people ON COMMIT DROP AS
                    SELECT person, gen_random_uuid()::text AS id
                    FROM (
                        SELECT "Author" AS person FROM "TicketComments"
                        UNION
                        SELECT "Technician" FROM "Tickets" WHERE nullif(btrim("Technician"), '') IS NOT NULL
                    ) names;

                INSERT INTO "AspNetUsers" ("Id", "DisplayName", "EmailConfirmed", "PhoneNumberConfirmed",
                    "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "CreatedAt")
                SELECT id, person, false, false, false, false, 0, CURRENT_TIMESTAMP FROM legacy_people;

                INSERT INTO "AspNetUsers" ("Id", "DisplayName", "EmailConfirmed", "PhoneNumberConfirmed",
                    "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "CreatedAt")
                SELECT unknown_reporter, 'Unknown reporter', false, false, false, false, 0, CURRENT_TIMESTAMP
                WHERE EXISTS (
                    SELECT 1 FROM "Tickets" t
                    WHERE NOT EXISTS (SELECT 1 FROM "AspNetUsers" u WHERE u."Id" = t."CreatedByUserId")
                );

                INSERT INTO "Issues" ("Id", "Title", "Description", "Status", "Priority", "ReporterId",
                    "CurrentTechnicianId", "CategoryId", "LocationId", "SpecificLocationDetails", "Asset", "CreatedAt", "UpdatedAt")
                SELECT substring(t."Id" FROM '^CF-([0-9]+)$')::integer, t."Title", t."Description",
                    CASE lower(replace(t."Status", ' ', ''))
                        WHEN 'assigned' THEN 'Assigned' WHEN 'inprogress' THEN 'InProgress'
                        WHEN 'resolved' THEN 'Resolved' WHEN 'closed' THEN 'Closed' ELSE 'Open' END,
                    CASE lower(t."Priority")
                        WHEN 'low' THEN 'Low' WHEN 'medium' THEN 'Medium' WHEN 'high' THEN 'High'
                        WHEN 'critical' THEN 'Critical' ELSE NULL END,
                    coalesce(reporter."Id", unknown_reporter), tech.id, category."Id", loc."Id",
                    t."Room", t."Asset", t."CreatedAt", t."UpdatedAt"
                FROM "Tickets" t
                JOIN "Categories" category ON category."Name" = t."Category"
                LEFT JOIN "Locations" loc ON loc."Name" = t."Building"
                LEFT JOIN "AspNetUsers" reporter ON reporter."Id" = t."CreatedByUserId"
                LEFT JOIN legacy_people tech ON tech.person = t."Technician";

                INSERT INTO "Comments" ("Id", "IssueId", "UserId", "AuthorRole", "CommentText", "IsStaffOnly", "CreatedAt")
                SELECT c."Id", substring(c."TicketId" FROM '^CF-([0-9]+)$')::integer, author.id,
                    c."Role", c."Body", false, c."CreatedAt"
                FROM "TicketComments" c JOIN legacy_people author ON author.person = c."Author";

                SELECT greatest(
                    (SELECT coalesce(max("Id")::bigint, 0) + 1 FROM "Issues"),
                    last_value + CASE WHEN is_called THEN 1 ELSE 0 END)
                INTO next_issue FROM "TicketNumberSeq";
                PERFORM setval(pg_get_serial_sequence('"Issues"', 'Id'), next_issue, false);
                PERFORM setval(pg_get_serial_sequence('"Comments"', 'Id'),
                    (SELECT coalesce(max("Id")::bigint, 0) + 1 FROM "Comments"), false);
            END $import$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Once the issue API accepts writes, replaying the old ticket tables would lose those edits.
        migrationBuilder.Sql("""
            DO $rollback$
            BEGIN
                IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114074804_Init') THEN
                    RAISE EXCEPTION 'Restore the pre-upgrade backup to revert a master ticket database.';
                END IF;
            END $rollback$;
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_Issues_AspNetUsers_CurrentTechnicianId",
            table: "Issues");

        migrationBuilder.DropIndex(
            name: "IX_Issues_CurrentTechnicianId",
            table: "Issues");

        migrationBuilder.DropColumn(
            name: "CurrentTechnicianId",
            table: "Issues");

        migrationBuilder.DropColumn(
            name: "Latitude",
            table: "Issues");

        migrationBuilder.DropColumn(
            name: "Longitude",
            table: "Issues");

        migrationBuilder.DropColumn(
            name: "FileName",
            table: "IssuePhotos");

        migrationBuilder.DropColumn(
            name: "AuthorRole",
            table: "Comments");

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Locations",
            type: "character varying(150)",
            maxLength: 150,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AlterColumn<decimal>(
            name: "Longitude",
            table: "Locations",
            type: "numeric(9,6)",
            precision: 9,
            scale: 6,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(9,6)",
            oldPrecision: 9,
            oldScale: 6,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "Latitude",
            table: "Locations",
            type: "numeric(9,6)",
            precision: 9,
            scale: 6,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(9,6)",
            oldPrecision: 9,
            oldScale: 6,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Title",
            table: "Issues",
            type: "character varying(250)",
            maxLength: 250,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AlterColumn<string>(
            name: "SpecificLocationDetails",
            table: "Issues",
            type: "character varying(250)",
            maxLength: 250,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Asset",
            table: "Issues",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Categories",
            type: "character varying(150)",
            maxLength: 150,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");
    }
}
