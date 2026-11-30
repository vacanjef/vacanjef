using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VacanJef.Core.Entities;

namespace VacanJef.Infrastructure.Data.Configurations;

// HU-018: consultas del chat
public class ConversacionConfiguration : IEntityTypeConfiguration<Conversacion>
{
    public const int MaximoAsunto = 120;

    public void Configure(EntityTypeBuilder<Conversacion> b)
    {
        b.ToTable("Conversaciones");
        b.Property(c => c.Asunto).HasMaxLength(MaximoAsunto).IsRequired();
        b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(10);

        b.HasOne(c => c.Cliente).WithMany()
            .HasForeignKey(c => c.ClienteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Usuario>().WithMany()
            .HasForeignKey(c => c.CerradaPorId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(c => new { c.ClienteId, c.Estado, c.UltimoMensajeEn }); // lista del dueño
        b.HasIndex(c => new { c.Estado, c.UltimoMensajeEn });               // bandeja del personal
    }
}
