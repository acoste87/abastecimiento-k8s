using System.Collections.Concurrent;
using Abastecimiento.Api.Modelos;

namespace Abastecimiento.Api.Datos;

// Guarda los pedidos en memoria. Es suficiente para la actividad, pero ojo:
// cada réplica tiene su propia lista y si el pod se reinicia los datos se pierden.
// En un caso real esto iría contra una base de datos.
public class RepositorioPedidos
{
    private readonly ConcurrentDictionary<int, PedidoAbastecimiento> _pedidos = new();
    private int _ultimoId;

    public RepositorioPedidos()
    {
        // Datos de ejemplo para que el servicio tenga algo que mostrar desde el arranque.
        Agregar(new NuevoPedido("Tienda Norte", "SKU-100245", "Cemento gris 50 kg", 120));
        Agregar(new NuevoPedido("Tienda Sur", "SKU-200310", "Pintura blanca 1 galón", 48));
        Agregar(new NuevoPedido("Tienda Occidente", "SKU-300577", "Tubo PVC 1/2 pulgada x 6 m", 300));
    }

    public IEnumerable<PedidoAbastecimiento> Listar() =>
        _pedidos.Values.OrderBy(p => p.Id);

    public PedidoAbastecimiento? Buscar(int id) =>
        _pedidos.TryGetValue(id, out var pedido) ? pedido : null;

    public PedidoAbastecimiento Agregar(NuevoPedido nuevo)
    {
        // Interlocked evita que dos peticiones al mismo tiempo reciban el mismo Id.
        var id = Interlocked.Increment(ref _ultimoId);
        var pedido = new PedidoAbastecimiento(
            id, nuevo.Tienda, nuevo.Sku, nuevo.Descripcion, nuevo.Cantidad,
            "Pendiente", DateTime.UtcNow);

        _pedidos[id] = pedido;
        return pedido;
    }
}
