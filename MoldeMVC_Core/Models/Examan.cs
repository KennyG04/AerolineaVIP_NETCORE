using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Examan
{
    public int CodExamen { get; set; }

    public string? Nombre { get; set; }

    public double? Precio { get; set; }

    public bool? Estado { get; set; }

    public virtual ICollection<Consultum> CodigoConsulta { get; set; } = new List<Consultum>();
}
