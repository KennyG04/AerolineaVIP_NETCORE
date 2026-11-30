using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Ciudad
{
    public int CodCiudad { get; set; }

    public string? NombreCiudad { get; set; }

    public string? CodZip { get; set; }

    public virtual ICollection<Clinica> Clinicas { get; set; } = new List<Clinica>();
}
