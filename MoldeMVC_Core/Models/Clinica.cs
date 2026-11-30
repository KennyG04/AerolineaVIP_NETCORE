using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Clinica
{
    public int CodClinica { get; set; }

    public string? Nombre { get; set; }

    public int CodCiudad { get; set; }

    public virtual Ciudad CodCiudadNavigation { get; set; } = null!;

    public virtual ICollection<Medico> Medicos { get; set; } = new List<Medico>();
}
