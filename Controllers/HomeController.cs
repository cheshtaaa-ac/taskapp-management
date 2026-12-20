
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskApp.Models;
using TaskApp.Services;

namespace TaskApp.Controllers;

public record Card(string Title, int N, string View);

[Authorize]
public class HomeController(UserManager<AppUser> um, Hierarchy h) : Controller
{
    public async Task<IActionResult> Index()
    {
        var me = (await um.GetUserAsync(User))!;
        var q = h.Visible(me, await h.Assignable(me, await um.GetRolesAsync(me)));
        var today = DateTime.UtcNow.Date;

        return View(new List<Card>
        {
            new("Assigned to me", await q.CountAsync(t => t.AssigneeId == me.Id), "assigned"),
            new("Created by me", await q.CountAsync(t => t.CreatorId == me.Id), "created"),
            new("Overdue", await q.CountAsync(t => t.Due < today && t.Status != "Done"), "overdue"),
            new("In progress", await q.CountAsync(t => t.Status == "InProgress"), "progress"),
            new("Completed", await q.CountAsync(t => t.Status == "Done"), "done"),
        });
    }
}
