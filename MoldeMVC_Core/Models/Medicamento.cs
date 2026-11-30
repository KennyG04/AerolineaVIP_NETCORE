using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Medicamento
{
    public int CodMedicamento { get; set; }

    public string? Nombre { get; set; }

    public double? Precio { get; set; }

    public bool? Estado { get; set; }

    public virtual ICollection<Consultum> CodigoConsulta { get; set; } = new List<Consultum>();
}
