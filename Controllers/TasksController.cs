
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TaskApp.Data;
using TaskApp.Models;
using TaskApp.Services;

namespace TaskApp.Controllers;

[Authorize]
public class TasksController(Db db, UserManager<AppUser> um, Hierarchy h) : Controller
{
    static readonly string[] Statuses = ["Todo", "InProgress", "InReview", "Done"];
    static readonly string[] Priorities = ["Low", "Medium", "High"];

    AppUser me = null!;
    List<string> team = [];

    public override async Task OnActionExecutionAsync(
        ActionExecutingContext c, ActionExecutionDelegate next)
    {
        me = (await um.GetUserAsync(User))!;
        team = await h.Assignable(me, await um.GetRolesAsync(me));
        await next();
    }

    public async Task<IActionResult> Index(string? view)
    {
        var q = h.Visible(me, team);
        var today = DateTime.UtcNow.Date;

        q = view switch
        {
            "assigned" => q.Where(t => t.AssigneeId == me.Id),
            "created" => q.Where(t => t.CreatorId == me.Id),
            "overdue" => q.Where(t => t.Due < today && t.Status != "Done"),
            "progress" => q.Where(t => t.Status == "InProgress"),
            "done" => q.Where(t => t.Status == "Done"),
            _ => q
        };

        return View(await q.Include(t => t.Assignee)
            .OrderBy(t => t.Due).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var t = await Find(id);
        if (t == null) return NotFound();

        ViewBag.CanEdit = CanManage(t);
        return View(t);
    }

    public async Task<IActionResult> Create() =>
        team.Count == 0
            ? StatusCode(403)
            : await Form(new WorkTask { Due = DateTime.Today.AddDays(7) });

    public async Task<IActionResult> Edit(int id)
    {
        var t = await Find(id);

        return t == null ? NotFound()
            : !CanManage(t) ? StatusCode(403)
            : await Form(t);
    }

    [HttpPost]
    public async Task<IActionResult> Save(
        int id, string title, string? details,
        string priority, DateTime due, string assigneeId)
    {
        if (string.IsNullOrWhiteSpace(title) || !Priorities.Contains(priority))
            return BadRequest();

        var t = id == 0
            ? new WorkTask { CompanyId = me.CompanyId, CreatorId = me.Id }
            : await Find(id);

        if (t == null) return NotFound();

        var allowed = id == 0 ? team.Count > 0 : CanManage(t);

        var badAssignee =
            (id == 0 || assigneeId != t.AssigneeId)
            && !team.Contains(assigneeId);

        if (!allowed || badAssignee)
            return StatusCode(403);

        t.Title = title.Trim();
        t.Details = details;
        t.Priority = priority;
        t.Due = due.Date;
        t.AssigneeId = assigneeId;

        if (id == 0)
            db.Tasks.Add(t);

        await db.SaveChangesAsync();

        return RedirectToAction("Details", new { id = t.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Status(int id, string status)
    {
        var t = await Find(id);

       if (t == null) return NotFound();
       if (t.AssigneeId != me.Id && !CanManage(t)) return StatusCode(403);
       if (!Statuses.Contains(status)) return BadRequest();

       t.Status = status; 
        await db.SaveChangesAsync();

        return RedirectToAction("Details", new { id });
    }

    Task<WorkTask?> Find(int id) =>
        h.Visible(me, team)
            .Include(t => t.Assignee)
            .Include(t => t.Creator)
            .FirstOrDefaultAsync(t => t.Id == id);

    bool CanManage(WorkTask t) =>
        t.CreatorId == me.Id || team.Contains(t.AssigneeId);

    async Task<IActionResult> Form(WorkTask t)
    {
        var people = await db.Users
            .Where(u => team.Contains(u.Id) || u.Id == t.AssigneeId)
            .ToListAsync();

        ViewBag.People = new SelectList(
            people, "Id", "FullName", t.AssigneeId);

        return View("Form", t);
    }
}
