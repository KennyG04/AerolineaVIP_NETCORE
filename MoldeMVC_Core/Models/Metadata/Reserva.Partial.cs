using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(ReservaMetadata))]
public partial class Reserva
{
    [BsonIgnore]
    public string EstadoBadgeClass => Estado switch
    {
        "CONFIRMADA" => "bg-success",
        "PENDIENTE" => "bg-warning text-dark",
        "CANCELADA" => "bg-danger",
        "EXPIRADA" => "bg-secondary",
        _ => "bg-dark"
    };

    [BsonIgnore]
    public bool PermitePago => Estado == "PENDIENTE";

    [BsonIgnore]
    public bool PermiteCancelacion => Estado is "PENDIENTE" or "CONFIRMADA";

    [BsonIgnore]
    public bool PermiteCheckIn => Estado == "CONFIRMADA";
}

public class ReservaMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Display(Name = "Código de Reserva")]
    public string? CodigoReserva { get; set; }

    [Required(ErrorMessage = "El usuario titular es obligatorio.")]
    [Display(Name = "Usuario Titular")]
    public string UsuarioId { get; set; } = string.Empty;

    [Display(Name = "Fecha de Creación")]
    public DateTime FechaCreacion { get; set; }

    [Display(Name = "Fecha de Expiración")]
    public DateTime? FechaExpiracion { get; set; }

    [Required(ErrorMessage = "El estado de la reserva es obligatorio.")]
    [Display(Name = "Estado")]
    public string Estado { get; set; } = "PENDIENTE";
}

public partial class ReservaPasajeroVuelo
{
    [BsonIgnore]
    public string CodigoAsiento => NumeroAsiento switch
    {
        1 => "1D",
        2 => "2D",
        3 => "2I",
        4 => "3D",
        5 => "3I",
        6 => "4D",
        7 => "4I",
        _ => $"#{NumeroAsiento}"
    };

    [BsonIgnore]
    public bool OcupaInventario => Estado is "CONFIRMADA" or "PENDIENTE";

    [BsonIgnore]
    public bool CheckInCompletado => CheckIn != null && CheckIn.Estado == "COMPLETADO";
}
