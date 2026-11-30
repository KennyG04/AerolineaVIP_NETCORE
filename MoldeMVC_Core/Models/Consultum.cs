using System;
using System.Collections.Generic;

namespace MoldeMVC_Core.Models;

public partial class Consultum
{
    public int CodigoConsulta { get; set; }

    public DateOnly? Fecha { get; set; }

    public int? HoraInicio { get; set; }

    public int? HoraFin { get; set; }

    public int? CodPaciente { get; set; }

    public int? CodMedico { get; set; }

    public virtual Medico? CodMedicoNavigation { get; set; }

    public virtual Paciente? CodPacienteNavigation { get; set; }

    public virtual ICollection<Examan> CodExamen { get; set; } = new List<Examan>();

    public virtual ICollection<Medicamento> CodMedicamentos { get; set; } = new List<Medicamento>();
}
