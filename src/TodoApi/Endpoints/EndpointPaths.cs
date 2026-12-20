namespace TodoApi.Endpoints;

/// <summary>Route paths used in more than one place (endpoints, middleware, Prometheus config).</summary>
public static class EndpointPaths
{
    public const string Api = "/api";
    public const string Todos = Api + "/todos";
    public const string Health = "/health";
    public const string Metrics = "/metrics";
}
