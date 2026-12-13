// abastecimiento-api
// Microservicio de pedidos de abastecimiento a tienda.
// Es pequeño a propósito: lo que se evalúa en la actividad es cómo se empaqueta,
// se configura y se despliega, no la lógica de negocio.

using Abastecimiento.Api.Datos;
using Abastecimiento.Api.Modelos;

var builder = WebApplication.CreateBuilder(args);

// Estos valores llegan como variables de entorno desde el chart de Helm
// (ConfigMap y Deployment). La imagen es la misma en dev y en prod;
// lo único que cambia entre ambientes es esta configuración.
var ambiente = builder.Configuration["AMBIENTE"] ?? "local";
var version = builder.Configuration["APP_VERSION"] ?? "sin-version";
var mensaje = builder.Configuration["MENSAJE_BIENVENIDA"] ?? "Microservicio de abastecimiento";

builder.Services.AddSingleton<RepositorioPedidos>();

// Kubernetes usa este chequeo para saber si el pod está vivo y listo para recibir tráfico.
builder.Services.AddHealthChecks();

var app = builder.Build();

app.Logger.LogInformation(
    "Iniciando abastecimiento-api versión {Version} en ambiente {Ambiente}", version, ambiente);

// Endpoint de información. Sirve para comprobar qué versión quedó desplegada
// y en qué pod cayó la petición (útil para ver el rolling update y las réplicas).
app.MapGet("/", () => new
{
    servicio = "abastecimiento-api",
    descripcion = "Pedidos de abastecimiento a tienda, ahora con despliegue automatico...",
    version,
    ambiente,
    mensaje,
    pod = Environment.MachineName,
    horaUtc = DateTime.UtcNow
});

app.MapHealthChecks("/health");

app.MapGet("/api/pedidos", (RepositorioPedidos repo) => repo.Listar());

app.MapGet("/api/pedidos/{id:int}", (int id, RepositorioPedidos repo) =>
    repo.Buscar(id) is { } pedido
        ? Results.Ok(pedido)
        : Results.NotFound(new { error = $"No existe el pedido {id}" }));

app.MapPost("/api/pedidos", (NuevoPedido nuevo, RepositorioPedidos repo) =>
{
    if (string.IsNullOrWhiteSpace(nuevo.Tienda) ||
        string.IsNullOrWhiteSpace(nuevo.Sku) ||
        nuevo.Cantidad <= 0)
    {
        return Results.BadRequest(new { error = "Tienda, SKU y una cantidad mayor a cero son obligatorios" });
    }

    var pedido = repo.Agregar(nuevo);
    return Results.Created($"/api/pedidos/{pedido.Id}", pedido);
});

app.Run();
