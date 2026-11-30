using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Paciente
{
    public int CodPaciente { get; set; }

    public string? Cedula { get; set; }

    public string? Nombre { get; set; }

    public DateOnly? FechaNacimiento { get; set; }

    public double? Peso { get; set; }

    public double? Altura { get; set; }

    public string? Foto { get; set; }

    public virtual ICollection<Consultum> Consulta { get; set; } = new List<Consultum>();
}
