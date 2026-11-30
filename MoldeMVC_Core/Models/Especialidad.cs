using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Especialidad
{
    public string CodEspecialidad { get; set; } = null!;

    public string? Nombre { get; set; }

    public virtual ICollection<Medico> Medicos { get; set; } = new List<Medico>();
}
