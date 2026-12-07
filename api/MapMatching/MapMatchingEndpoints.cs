using Npgsql;

/// <summary>
/// Endpoints for the Map Matching results, all under /api/map-matching.
/// Beijing trips use osm_edges and the trajectories table.
/// Porto trips (datasets starting with "porto_") use the diffmm_porto tables.
/// </summary>
public static class MapMatchingEndpoints
{
    public static void Map(WebApplication app)
    {
        var dataSource = NpgsqlDataSource.Create(Database.ConnectionString(app.Configuration));
        var api = app.MapGroup("/api/map-matching");

        // Which datasets have results, and how many trips each algorithm has matched
        api.MapGet("/datasets", async () =>
        {
            await using var command = dataSource.CreateCommand(
                """
                SELECT coalesce(json_agg(d ORDER BY d.source, d.dataset, d.algorithm), '[]')
                FROM (
                    SELECT source, dataset, algorithm, count(*) AS trips
                    FROM map_matching.matched_trajectories
                    GROUP BY source, dataset, algorithm
                ) AS d;
                """
            );

            var json = (string)(await command.ExecuteScalarAsync())!;
            return Results.Content(json, "application/json");
        });

        // Matched trips, 100 per page. originId and destinationId are optional filters:
        // origin is the start node of the first road, destination is the end node of the last road.
        api.MapGet("/trips", async (string dataset, string algorithm, int page = 0, long? originId = null, long? destinationId = null) =>
        {
            if (page < 0) return Results.BadRequest("page must be 0 or more");

            // Beijing and Porto keep their GPS points in different tables
            var gpsCount = dataset.StartsWith("porto_") ? PortoGpsCount : BeijingGpsCount;

            await using var command = dataSource.CreateCommand(
                $"""
                SELECT coalesce(json_agg(json_build_object(
                    'trajectoryId', p.trajectory_id,
                    'status', p.status,
                    'originId', p.origin_node_id,
                    'destinationId', p.destination_node_id,
                    'roadPoints', p.road_points,
                    'gpsPoints', {gpsCount}
                ) ORDER BY p.taxi_id, p.trajectory_id), '[]')
                FROM (
                    SELECT *
                    FROM map_matching.matched_trajectories
                    WHERE dataset = @dataset
                      AND algorithm = @algorithm
                      AND (@originId::bigint IS NULL OR origin_node_id = @originId)
                      AND (@destinationId::bigint IS NULL OR destination_node_id = @destinationId)
                    ORDER BY taxi_id, trajectory_id
                    LIMIT 100 OFFSET @offset
                ) AS p;
                """
            );
            command.Parameters.AddWithValue("dataset", dataset);
            command.Parameters.AddWithValue("algorithm", algorithm);
            command.Parameters.AddWithValue("originId", (object?)originId ?? DBNull.Value);
            command.Parameters.AddWithValue("destinationId", (object?)destinationId ?? DBNull.Value);
            command.Parameters.AddWithValue("offset", (long)page * 100);

            var json = (string)(await command.ExecuteScalarAsync())!;
            return Results.Content(json, "application/json");
        });

        // One trip for the map: the GPS points, the true route and our matched route as GeoJSON,
        // plus the ids of the true roads
        api.MapGet("/trips/{trajectoryId}", async (string trajectoryId, string dataset, string algorithm) =>
        {
            var sql = dataset.StartsWith("porto_") ? PortoTrip : BeijingTrip;

            await using var command = dataSource.CreateCommand(sql);
            command.Parameters.AddWithValue("dataset", dataset);
            command.Parameters.AddWithValue("algorithm", algorithm);
            command.Parameters.AddWithValue("trajectoryId", trajectoryId);

            var json = await command.ExecuteScalarAsync() as string;
            if (json is null) return Results.NotFound();
            return Results.Content(json, "application/json");
        });
    }

    // Beijing: all GPS points of a trip are in one jsonb array
    const string BeijingGpsCount =
        """
        (SELECT jsonb_array_length(t.gps_points) FROM trajectories t
         WHERE t.dataset = p.dataset AND t.taxi_id = p.taxi_id AND t.trajectory_id = p.trajectory_id)
        """;

    // Porto: one row per GPS point, and the dataset name is "porto_" + split (e.g. porto_valid)
    const string PortoGpsCount =
        """
        (SELECT count(*) FROM diffmm_porto.gps_points g
         WHERE g.split = substr(p.dataset, 7) AND g.trip_id = p.trajectory_id::int)
        """;

    const string BeijingTrip =
        """
        SELECT json_build_object(
            'gps', (
                -- gps_points rows look like [?, timestamp, lon, lat]
                SELECT ST_AsGeoJSON(ST_Collect(ST_MakePoint((point->>2)::float8, (point->>3)::float8)))::json
                FROM trajectories t, jsonb_array_elements(t.gps_points) point
                WHERE t.dataset = m.dataset AND t.trajectory_id = m.trajectory_id
            ),
            'trueRoute', (
                -- road_points rows look like [edge_id, enter_time, speed, duration]
                SELECT ST_AsGeoJSON(ST_Collect(e.geometry))::json
                FROM trajectories t, jsonb_array_elements(t.road_points) road, osm_edges e
                WHERE t.dataset = m.dataset AND t.trajectory_id = m.trajectory_id
                  AND e.fid = (road->>0)::bigint
            ),
            'matchedRoute', (
                SELECT ST_AsGeoJSON(ST_Collect(e.geometry))::json
                FROM jsonb_array_elements(m.road_points) road, osm_edges e
                WHERE e.fid = road::text::bigint
            ),
            -- The ids of the true roads, so the page can count how many we found
            'trueRoadPoints', (
                SELECT jsonb_agg((road->>0)::bigint)
                FROM trajectories t, jsonb_array_elements(t.road_points) road
                WHERE t.dataset = m.dataset AND t.trajectory_id = m.trajectory_id
            )
        )
        FROM map_matching.matched_trajectories m
        WHERE m.dataset = @dataset AND m.algorithm = @algorithm AND m.trajectory_id = @trajectoryId;
        """;

    // Porto has the real road for every GPS point (matched_edge_id), so the true route is those roads
    const string PortoTrip =
        """
        SELECT json_build_object(
            'gps', (
                SELECT ST_AsGeoJSON(ST_Collect(g.geometry ORDER BY g.point_no))::json
                FROM diffmm_porto.gps_points g
                WHERE g.split = substr(m.dataset, 7) AND g.trip_id = m.trajectory_id::int
            ),
            'trueRoute', (
                SELECT ST_AsGeoJSON(ST_Collect(e.geometry))::json
                FROM diffmm_porto.edges e
                WHERE e.edge_id IN (
                    SELECT g.matched_edge_id FROM diffmm_porto.gps_points g
                    WHERE g.split = substr(m.dataset, 7) AND g.trip_id = m.trajectory_id::int
                )
            ),
            'matchedRoute', (
                SELECT ST_AsGeoJSON(ST_Collect(e.geometry))::json
                FROM jsonb_array_elements(m.road_points) road, diffmm_porto.edges e
                WHERE e.edge_id = road::text::int
            ),
            -- The ids of the true roads, so the page can count how many we found
            'trueRoadPoints', (
                SELECT jsonb_agg(DISTINCT g.matched_edge_id)
                FROM diffmm_porto.gps_points g
                WHERE g.split = substr(m.dataset, 7) AND g.trip_id = m.trajectory_id::int
            )
        )
        FROM map_matching.matched_trajectories m
        WHERE m.dataset = @dataset AND m.algorithm = @algorithm AND m.trajectory_id = @trajectoryId;
        """;
}