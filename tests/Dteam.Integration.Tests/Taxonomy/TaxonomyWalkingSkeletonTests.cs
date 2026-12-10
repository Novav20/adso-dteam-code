using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Dteam.Contracts.Taxonomy;
using Npgsql;
using Shouldly;

namespace Dteam.Integration.Tests.Taxonomy;

public sealed class TaxonomyWalkingSkeletonTests
{
    [Fact]
    public async Task EquipmentClasses_Crud_And_SchemaParity_ShouldPass()
    {
        IDistributedApplicationTestingBuilder appHost =
            await DistributedApplicationTestingBuilder.CreateAsync<Projects.Dteam_AppHost>();

        await using DistributedApplication app = await appHost.BuildAsync();
        await app.StartAsync();

        await app.ResourceNotifications.WaitForResourceHealthyAsync("api");

        HttpClient http = app.CreateHttpClient("api");

        // 0. /health readiness check
        HttpResponseMessage healthResp = await http.GetAsync("/health");
        healthResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 1. Validation 400 Bad Request + extensions["errorCode"]
        HttpResponseMessage badResp = await http.PostAsJsonAsync(
            "/api/v1/taxonomy/equipment-classes",
            new CreateEquipmentClassRequest("", null, null));
        badResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (JsonDocument badJson = await JsonDocument.ParseAsync(await badResp.Content.ReadAsStreamAsync()))
        {
            badJson.RootElement.GetProperty("errorCode").GetString()
                .ShouldBe("TAX.EQUIPMENT_CLASS.CLASS_NAME_REQUIRED");
        }

        // 2. POST -> 201 Created
        CreateEquipmentClassRequest createReq = new(
            "Centrifugal Pump",
            "API 610 heavy-duty process pump",
            "API 610");
        HttpResponseMessage createResp = await http.PostAsJsonAsync("/api/v1/taxonomy/equipment-classes", createReq);
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        EquipmentClassDto? created = await createResp.Content.ReadFromJsonAsync<EquipmentClassDto>();
        created.ShouldNotBeNull();
        created.ClassName.ShouldBe("Centrifugal Pump");

        // 3. Duplicate POST -> 409 Conflict + extensions["errorCode"]
        HttpResponseMessage dupResp = await http.PostAsJsonAsync("/api/v1/taxonomy/equipment-classes", createReq);
        dupResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using (JsonDocument dupJson = await JsonDocument.ParseAsync(await dupResp.Content.ReadAsStreamAsync()))
        {
            dupJson.RootElement.GetProperty("errorCode").GetString()
                .ShouldBe("TAX.EQUIPMENT_CLASS.DUPLICATE_CLASS_NAME");
        }

        // 4. GET list -> 200 OK
        List<EquipmentClassDto>? list = await http.GetFromJsonAsync<List<EquipmentClassDto>>(
            "/api/v1/taxonomy/equipment-classes");
        list.ShouldNotBeNull();
        list.ShouldContain(x => x.Id == created.Id);

        // 5. GET by id -> 200 OK
        EquipmentClassDto? fetched = await http.GetFromJsonAsync<EquipmentClassDto>(
            $"/api/v1/taxonomy/equipment-classes/{created.Id}");
        fetched.ShouldNotBeNull();
        fetched.Id.ShouldBe(created.Id);

        // 6. PUT -> 200 OK
        UpdateEquipmentClassRequest updateReq = new(
            "Centrifugal Pump API-610",
            "Updated description",
            "API 610 12th Ed");
        HttpResponseMessage putResp = await http.PutAsJsonAsync(
            $"/api/v1/taxonomy/equipment-classes/{created.Id}",
            updateReq);
        putResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        EquipmentClassDto? updated = await putResp.Content.ReadFromJsonAsync<EquipmentClassDto>();
        updated!.ClassName.ShouldBe("Centrifugal Pump API-610");

        // 7. DELETE -> 204 NoContent, then GET -> 404 NotFound
        HttpResponseMessage delResp = await http.DeleteAsync($"/api/v1/taxonomy/equipment-classes/{created.Id}");
        delResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        HttpResponseMessage getAfterDel = await http.GetAsync($"/api/v1/taxonomy/equipment-classes/{created.Id}");
        getAfterDel.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // 8. Verify PG >= 18, timescaledb availability, and tax.equipment_classes schema parity
        string? connStr = await app.GetConnectionStringAsync("dteamdb");
        connStr.ShouldNotBeNullOrWhiteSpace();

        await using NpgsqlConnection conn = new(connStr);
        await conn.OpenAsync();

        await using (NpgsqlCommand verCmd = new("SHOW server_version_num;", conn))
        {
            string? verNum = (string?)await verCmd.ExecuteScalarAsync();
            int.Parse(verNum!).ShouldBeGreaterThanOrEqualTo(180000);
        }

        await using (NpgsqlCommand tsCmd = new(
            "SELECT COUNT(*) FROM pg_available_extensions WHERE name = 'timescaledb';",
            conn))
        {
            long tsCount = (long)(await tsCmd.ExecuteScalarAsync())!;
            tsCount.ShouldBeGreaterThan(0);
        }

        await using NpgsqlCommand colCmd = new(
            """
            SELECT column_name, data_type, character_maximum_length, is_nullable, column_default
            FROM information_schema.columns
            WHERE table_schema = 'tax' AND table_name = 'equipment_classes'
            ORDER BY ordinal_position;
            """,
            conn);
        await using (NpgsqlDataReader reader = await colCmd.ExecuteReaderAsync())
        {
            Dictionary<string, (string DataType, int? MaxLen, string IsNullable, string? Default)> cols = [];
            while (await reader.ReadAsync())
            {
                cols[reader.GetString(0)] = (
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4));
            }

            cols.ShouldContainKey("id");
            cols["id"].DataType.ShouldBe("uuid");
            cols["id"].IsNullable.ShouldBe("NO");
            cols["id"].Default.ShouldNotBeNull();
            cols["id"].Default!.ShouldContain("uuidv7");

            cols.ShouldContainKey("class_name");
            cols["class_name"].DataType.ShouldBe("character varying");
            cols["class_name"].MaxLen.ShouldBe(120);
            cols["class_name"].IsNullable.ShouldBe("NO");

            cols.ShouldContainKey("description");
            cols["description"].DataType.ShouldBe("character varying");
            cols["description"].MaxLen.ShouldBe(255);
            cols["description"].IsNullable.ShouldBe("YES");

            cols.ShouldContainKey("manufacturer_standard");
            cols["manufacturer_standard"].DataType.ShouldBe("character varying");
            cols["manufacturer_standard"].MaxLen.ShouldBe(120);
            cols["manufacturer_standard"].IsNullable.ShouldBe("YES");
        }

        await using NpgsqlCommand pkCmd = new(
            """
            SELECT COUNT(*) FROM pg_constraint c
            JOIN pg_class t ON c.conrelid = t.oid
            JOIN pg_namespace n ON t.relnamespace = n.oid
            WHERE n.nspname = 'tax' AND t.relname = 'equipment_classes'
              AND c.conname = 'pk_equipment_classes' AND c.contype = 'p';
            """,
            conn);
        ((long)(await pkCmd.ExecuteScalarAsync())!).ShouldBe(1);

        await using NpgsqlCommand uqCmd = new(
            """
            SELECT COUNT(*) FROM pg_indexes
            WHERE schemaname = 'tax' AND tablename = 'equipment_classes'
              AND indexname = 'uq_equipment_classes_class_name';
            """,
            conn);
        ((long)(await uqCmd.ExecuteScalarAsync())!).ShouldBe(1);
    }
}
