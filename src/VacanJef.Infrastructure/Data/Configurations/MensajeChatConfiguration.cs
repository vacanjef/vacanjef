using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VacanJef.Core.Entities;

namespace VacanJef.Infrastructure.Data.Configurations;

// HU-018: mensajes del chat
public class MensajeChatConfiguration : IEntityTypeConfiguration<MensajeChat>
{
    public const int MaximoTexto = 1000;

    public void Configure(EntityTypeBuilder<MensajeChat> b)
    {
        b.ToTable("MensajesChat");
        b.Property(m => m.Texto).HasMaxLength(MaximoTexto).IsRequired();

        b.HasOne(m => m.Conversacion).WithMany(c => c.Mensajes)
            .HasForeignKey(m => m.ConversacionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(m => m.Autor).WithMany()
            .HasForeignKey(m => m.AutorId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(m => new { m.ConversacionId, m.EnviadoEn });
    }
}
