using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Data;

public partial class PacienteDbFotoContext : DbContext
{
    public PacienteDbFotoContext()
    {
    }

    public PacienteDbFotoContext(DbContextOptions<PacienteDbFotoContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Ciudad> Ciudads { get; set; }

    public virtual DbSet<Clinica> Clinicas { get; set; }

    public virtual DbSet<Consultum> Consulta { get; set; }

    public virtual DbSet<Especialidad> Especialidads { get; set; }

    public virtual DbSet<Examan> Examen { get; set; }

    public virtual DbSet<Medicamento> Medicamentos { get; set; }

    public virtual DbSet<Medico> Medicos { get; set; }

    public virtual DbSet<Paciente> Pacientes { get; set; }

//    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
//#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
//        => optionsBuilder.UseSqlServer("server=.; database=PacienteDB_Foto; integrated security=true; TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ciudad>(entity =>
        {
            entity.HasKey(e => e.CodCiudad).HasName("PK__Ciudad__1EF7575F32009C1D");

            entity.ToTable("Ciudad");

            entity.Property(e => e.CodCiudad).HasColumnName("codCiudad");
            entity.Property(e => e.CodZip)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("codZip");
            entity.Property(e => e.NombreCiudad)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombreCiudad");
        });

        modelBuilder.Entity<Clinica>(entity =>
        {
            entity.HasKey(e => e.CodClinica).HasName("PK__Clinica__644DE9103AFA1DF8");

            entity.ToTable("Clinica");

            entity.Property(e => e.CodClinica).HasColumnName("codClinica");
            entity.Property(e => e.CodCiudad).HasColumnName("codCiudad");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");

            entity.HasOne(d => d.CodCiudadNavigation).WithMany(p => p.Clinicas)
                .HasForeignKey(d => d.CodCiudad)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Clinica__codCiud__35BCFE0A");
        });

        modelBuilder.Entity<Consultum>(entity =>
        {
            entity.HasKey(e => e.CodigoConsulta).HasName("PK__Consulta__7B13EB4ABE0C05A1");

            entity.Property(e => e.CodigoConsulta).HasColumnName("codigoConsulta");
            entity.Property(e => e.CodMedico).HasColumnName("codMedico");
            entity.Property(e => e.CodPaciente).HasColumnName("codPaciente");
            entity.Property(e => e.Fecha).HasColumnName("fecha");
            entity.Property(e => e.HoraFin).HasColumnName("horaFin");
            entity.Property(e => e.HoraInicio).HasColumnName("horaInicio");

            entity.HasOne(d => d.CodMedicoNavigation).WithMany(p => p.Consulta)
                .HasForeignKey(d => d.CodMedico)
                .HasConstraintName("FK__Consulta__codMed__398D8EEE");

            entity.HasOne(d => d.CodPacienteNavigation).WithMany(p => p.Consulta)
                .HasForeignKey(d => d.CodPaciente)
                .HasConstraintName("FK__Consulta__codPac__38996AB5");

            entity.HasMany(d => d.CodExamen).WithMany(p => p.CodigoConsulta)
                .UsingEntity<Dictionary<string, object>>(
                    "ConsultaExaman",
                    r => r.HasOne<Examan>().WithMany()
                        .HasForeignKey("CodExamen")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK__ConsultaE__codEx__3B75D760"),
                    l => l.HasOne<Consultum>().WithMany()
                        .HasForeignKey("CodigoConsulta")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK__ConsultaE__codig__3A81B327"),
                    j =>
                    {
                        j.HasKey("CodigoConsulta", "CodExamen").HasName("PK__Consulta__6B24B0B7FB8B0F38");
                        j.ToTable("ConsultaExamen");
                        j.IndexerProperty<int>("CodigoConsulta").HasColumnName("codigoConsulta");
                        j.IndexerProperty<int>("CodExamen").HasColumnName("codExamen");
                    });

            entity.HasMany(d => d.CodMedicamentos).WithMany(p => p.CodigoConsulta)
                .UsingEntity<Dictionary<string, object>>(
                    "ConsultaMedicamento",
                    r => r.HasOne<Medicamento>().WithMany()
                        .HasForeignKey("CodMedicamento")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK__ConsultaM__codMe__3D5E1FD2"),
                    l => l.HasOne<Consultum>().WithMany()
                        .HasForeignKey("CodigoConsulta")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK__ConsultaM__codig__3C69FB99"),
                    j =>
                    {
                        j.HasKey("CodigoConsulta", "CodMedicamento").HasName("PK__Consulta__489EF5FD5E716BC3");
                        j.ToTable("ConsultaMedicamento");
                        j.IndexerProperty<int>("CodigoConsulta").HasColumnName("codigoConsulta");
                        j.IndexerProperty<int>("CodMedicamento").HasColumnName("codMedicamento");
                    });
        });

        modelBuilder.Entity<Especialidad>(entity =>
        {
            entity.HasKey(e => e.CodEspecialidad).HasName("PK__Especial__7424CD595F57D560");

            entity.ToTable("Especialidad");

            entity.Property(e => e.CodEspecialidad)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("codEspecialidad");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");
        });

        modelBuilder.Entity<Examan>(entity =>
        {
            entity.HasKey(e => e.CodExamen).HasName("PK__Examen__0375BFD076918703");

            entity.Property(e => e.CodExamen).HasColumnName("codExamen");
            entity.Property(e => e.Estado).HasColumnName("estado");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");
            entity.Property(e => e.Precio).HasColumnName("precio");
        });

        modelBuilder.Entity<Medicamento>(entity =>
        {
            entity.HasKey(e => e.CodMedicamento).HasName("PK__Medicame__38D1EB72472370AB");

            entity.ToTable("Medicamento");

            entity.Property(e => e.CodMedicamento).HasColumnName("codMedicamento");
            entity.Property(e => e.Estado).HasColumnName("estado");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");
            entity.Property(e => e.Precio).HasColumnName("precio");
        });

        modelBuilder.Entity<Medico>(entity =>
        {
            entity.HasKey(e => e.CodMedico).HasName("PK__Medico__AB25CE0B73161AFB");

            entity.ToTable("Medico");

            entity.Property(e => e.CodMedico).HasColumnName("codMedico");
            entity.Property(e => e.CodClinica).HasColumnName("codClinica");
            entity.Property(e => e.CodEspecialidad)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("codEspecialidad");
            entity.Property(e => e.HoraFin).HasColumnName("horaFin");
            entity.Property(e => e.HoraInicio).HasColumnName("horaInicio");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");

            entity.HasOne(d => d.CodClinicaNavigation).WithMany(p => p.Medicos)
                .HasForeignKey(d => d.CodClinica)
                .HasConstraintName("FK__Medico__codClini__36B12243");

            entity.HasOne(d => d.CodEspecialidadNavigation).WithMany(p => p.Medicos)
                .HasForeignKey(d => d.CodEspecialidad)
                .HasConstraintName("FK__Medico__codEspec__37A5467C");
        });

        modelBuilder.Entity<Paciente>(entity =>
        {
            entity.HasKey(e => e.CodPaciente).HasName("PK__Paciente__03C453BBEF910755");

            entity.ToTable("Paciente");

            entity.Property(e => e.CodPaciente).HasColumnName("codPaciente");
            entity.Property(e => e.Altura).HasColumnName("altura");
            entity.Property(e => e.Cedula)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("cedula");
            entity.Property(e => e.FechaNacimiento).HasColumnName("fechaNacimiento");
            entity.Property(e => e.Foto)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("foto");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("nombre");
            entity.Property(e => e.Peso).HasColumnName("peso");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
