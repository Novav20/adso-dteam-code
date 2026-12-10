using System.Net;
using System.Net.Http.Json;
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

        HttpClient http = app.CreateHttpClient("api");

        // 1. POST -> 201 Created
        CreateEquipmentClassRequest createReq = new(
            "Centrifugal Pump",
            "API 610 heavy-duty process pump",
            "API 610");
        HttpResponseMessage createResp = await http.PostAsJsonAsync("/api/v1/taxonomy/equipment-classes", createReq);
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        EquipmentClassDto? created = await createResp.Content.ReadFromJsonAsync<EquipmentClassDto>();
        created.ShouldNotBeNull();
        created!.ClassName.ShouldBe("Centrifugal Pump");

        // 2. Duplicate POST -> 409 Conflict
        HttpResponseMessage dupResp = await http.PostAsJsonAsync("/api/v1/taxonomy/equipment-classes", createReq);
        dupResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // 3. GET by id -> 200 OK
        EquipmentClassDto? fetched = await http.GetFromJsonAsync<EquipmentClassDto>(
            $"/api/v1/taxonomy/equipment-classes/{created.Id}");
        fetched.ShouldNotBeNull();
        fetched!.Id.ShouldBe(created.Id);

        // 4. PUT -> 200 OK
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

        // 5. DELETE -> 204 NoContent, then GET -> 404 NotFound
        HttpResponseMessage delResp = await http.DeleteAsync($"/api/v1/taxonomy/equipment-classes/{created.Id}");
        delResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        HttpResponseMessage getAfterDel = await http.GetAsync($"/api/v1/taxonomy/equipment-classes/{created.Id}");
        getAfterDel.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // 6. Verify tax.equipment_classes schema parity against DT-ERD-001.sql L15-23
        string? connStr = await app.GetConnectionStringAsync("dteamdb");
        connStr.ShouldNotBeNullOrWhiteSpace();

        await using NpgsqlConnection conn = new(connStr);
        await conn.OpenAsync();

        await using NpgsqlCommand colCmd = new(
            """
            SELECT column_name, data_type, character_maximum_length, is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'tax' AND table_name = 'equipment_classes'
            ORDER BY ordinal_position;
            """,
            conn);
        await using NpgsqlDataReader reader = await colCmd.ExecuteReaderAsync();
        Dictionary<string, (string DataType, int? MaxLen, string IsNullable)> cols = [];
        while (await reader.ReadAsync())
        {
            cols[reader.GetString(0)] = (
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetString(3));
        }

        cols.ShouldContainKey("id");
        cols["id"].DataType.ShouldBe("uuid");
        cols["id"].IsNullable.ShouldBe("NO");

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
}
