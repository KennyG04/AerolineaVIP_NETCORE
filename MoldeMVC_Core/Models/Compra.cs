using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Compra
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("reservaId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ReservaId { get; set; } = string.Empty;

    [BsonElement("fechaCompra")]
    public DateTime FechaCompra { get; set; } = DateTime.UtcNow;

    [BsonElement("importe")]
    [BsonRepresentation(BsonType.Double)]
    public decimal Importe { get; set; }

    [BsonElement("moneda")]
    public string Moneda { get; set; } = "USD";

    [BsonElement("estado")]
    public string Estado { get; set; } = "PENDIENTE";

    [BsonElement("claveIdempotencia")]
    public string ClaveIdempotencia { get; set; } = Guid.NewGuid().ToString();

    [BsonElement("pagos")]
    public List<Pago> Pagos { get; set; } = new();

    [BsonElement("comprobantes")]
    public List<Comprobante> Comprobantes { get; set; } = new();
}

[BsonIgnoreExtraElements]
public partial class Pago
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("fechaPago")]
    public DateTime FechaPago { get; set; } = DateTime.UtcNow;

    [BsonElement("importe")]
    [BsonRepresentation(BsonType.Double)]
    public decimal Importe { get; set; }

    [BsonElement("estado")]
    public string Estado { get; set; } = "PENDIENTE";

    [BsonElement("metodoPago")]
    public string MetodoPago { get; set; } = "TARJETA_CREDITO";

    [BsonElement("marcaTarjeta")]
    public string MarcaTarjeta { get; set; } = "VISA";

    [BsonElement("ultimosCuatroDigitos")]
    public string UltimosCuatroDigitos { get; set; } = "0000";

    [BsonElement("nombreTitular")]
    public string? NombreTitular { get; set; }

    [BsonElement("codigoOperacion")]
    public string CodigoOperacion { get; set; } = string.Empty;

    [BsonElement("esSimulado")]
    public bool EsSimulado { get; set; } = true;

    [BsonElement("mensajeResultado")]
    public string? MensajeResultado { get; set; }
}

[BsonIgnoreExtraElements]
public partial class Comprobante
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("tipo")]
    public string Tipo { get; set; } = "CONFIRMACION";

    [BsonElement("numero")]
    public string Numero { get; set; } = string.Empty;

    [BsonElement("fechaEmision")]
    public DateTime FechaEmision { get; set; } = DateTime.UtcNow;

    [BsonElement("estado")]
    public string Estado { get; set; } = "EMITIDO";
}
