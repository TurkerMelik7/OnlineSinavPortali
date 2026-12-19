using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using OnlineSinavPortali.Data;

namespace OnlineSinavPortali.Hubs;

/// <summary>
/// Yönetici paneli canlı güncelleme merkezi (/hubs/admin). Yalnızca Admin rolündekiler bağlanabilir;
/// bağlananlar "Admins" grubuna eklenir. İstemciden sunucuya çağrı yoktur: yalnızca sunucu olay yayınlar.
/// Öğrenci tarafı bu hub'a bağlanmaz.
/// </summary>
[Authorize(Roles = AppRoles.Admin)]
public class AdminHub : Hub
{
    public const string AdminsGroup = "Admins";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
        await base.OnConnectedAsync();
    }
}
