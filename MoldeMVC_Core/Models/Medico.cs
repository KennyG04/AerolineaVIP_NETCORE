using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Medico
{
    public int CodMedico { get; set; }

    public string? Nombre { get; set; }

    public int? HoraInicio { get; set; }

    public int? HoraFin { get; set; }

    public string? CodEspecialidad { get; set; }

    public int? CodClinica { get; set; }

    public virtual Clinica? CodClinicaNavigation { get; set; }

    public virtual Especialidad? CodEspecialidadNavigation { get; set; }

    public virtual ICollection<Consultum> Consulta { get; set; } = new List<Consultum>();
}
