using System.Globalization;
using Microsoft.AspNetCore.SignalR;
using VacanJef.Web.Models.Chat;
using VacanJef.Web.Servicios;

namespace VacanJef.Web.Notificaciones;

// HU-018: el chat usa la misma conexión de SignalR que las notificaciones (HU-009),
// así cada usuario abre una sola conexión (el plan F1 de Azure admite pocas a la vez).
public class EmisorChatSignalR(IHubContext<NotificacionesHub> hub) : IEmisorChat
{
    public const string Evento = "mensajeChat";

    public Task EnviarAsync(IReadOnlyCollection<int> usuarios, MensajeChatViewModel mensaje) =>
        hub.Clients.Users(usuarios.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList())
            .SendAsync(Evento, mensaje);
}
