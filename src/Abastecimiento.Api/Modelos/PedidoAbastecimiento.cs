namespace Abastecimiento.Api.Modelos;

// Un pedido de abastecimiento: lo que una tienda le pide al centro de distribución.
public record PedidoAbastecimiento(
    int Id,
    string Tienda,
    string Sku,
    string Descripcion,
    int Cantidad,
    string Estado,
    DateTime FechaCreacion);

// Lo que llega en el POST. El Id, el estado y la fecha los pone el servicio.
public record NuevoPedido(
    string Tienda,
    string Sku,
    string Descripcion,
    int Cantidad);
