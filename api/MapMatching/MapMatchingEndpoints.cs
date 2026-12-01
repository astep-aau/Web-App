using Npgsql;

/// <summary>
/// Endpoints for the Map Matching results, all under /api/map-matching.
/// A trip is matched to a list of road segments (osm_edges.fid) by FMM or STMATCH.
/// </summary>
public static class MapMatchingEndpoints
{
    public static void Map(WebApplication app)
    {
        var dataSource = NpgsqlDataSource.Create(Database.ConnectionString(app.Configuration));
        var api = app.MapGroup("/api/map-matching");

        // Matched trips, 100 per page. originId and destinationId are optional filters:
        // origin is the start node of the first road, destination is the end node of the last road.
        api.MapGet("/trips", async (string dataset, string algorithm, int page = 0, long? originId = null, long? destinationId = null) =>
        {
            if (page < 0) return Results.BadRequest("page must be 0 or more");

            await using var command = dataSource.CreateCommand(
                """
                SELECT coalesce(json_agg(trip), '[]')
                FROM (
                    SELECT m.trajectory_id AS "trajectoryId",
                           m.status,
                           start_edge.u AS "originId",
                           end_edge.v AS "destinationId",
                           m.road_points AS "roadPoints"
                    FROM map_matching.matched_trajectories m
                    LEFT JOIN osm_edges start_edge ON start_edge.fid = (m.road_points->>0)::bigint
                    LEFT JOIN osm_edges end_edge ON end_edge.fid = (m.road_points->>-1)::bigint
                    WHERE m.dataset = @dataset
                      AND m.algorithm = @algorithm
                      AND (@originId::bigint IS NULL OR start_edge.u = @originId)
                      AND (@destinationId::bigint IS NULL OR end_edge.v = @destinationId)
                    ORDER BY m.taxi_id, m.trajectory_id
                    LIMIT 100 OFFSET @offset
                ) AS trip;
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

        // One trip for the map: the GPS points, the true route from the dataset and our matched route, as GeoJSON.
        api.MapGet("/trips/{trajectoryId}", async (string trajectoryId, string dataset, string algorithm) =>
        {
            await using var command = dataSource.CreateCommand(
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
                    )
                )
                FROM map_matching.matched_trajectories m
                WHERE m.dataset = @dataset AND m.algorithm = @algorithm AND m.trajectory_id = @trajectoryId;
                """
            );
            command.Parameters.AddWithValue("dataset", dataset);
            command.Parameters.AddWithValue("algorithm", algorithm);
            command.Parameters.AddWithValue("trajectoryId", trajectoryId);

            var json = await command.ExecuteScalarAsync() as string;
            if (json is null) return Results.NotFound();
            return Results.Content(json, "application/json");
        });
    }
}
