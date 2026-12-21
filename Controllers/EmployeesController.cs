
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TaskApp.Data;
using TaskApp.Models;
using TaskApp.Services;

namespace TaskApp.Controllers;

public record EmpRow(string Id, string Name, string Email, string? Dept, string? Manager, string Role, bool Active);

[Authorize(Roles = "Admin")]
public class EmployeesController(Db db, UserManager<AppUser> um, Hierarchy h) : Controller
{
    static readonly string[] Roles = ["Manager", "TeamLead", "Employee"];

    public async Task<IActionResult> Index()
    {
        var cid = await CompanyId();
        var rows = await (from u in db.Users
                          where u.CompanyId == cid
                          join ur in db.UserRoles on u.Id equals ur.UserId
                          join r in db.Roles on ur.RoleId equals r.Id
                          orderby u.FullName
                          select new EmpRow(u.Id, u.FullName, u.Email!, u.Department, u.Manager!.FullName, r.Name!, u.Active))
                         .ToListAsync();
        return View(rows);
    }

    public Task<IActionResult> Create() => Form(new AppUser());

    [HttpPost]
    public async Task<IActionResult> Create(string name, string email, string password, string role, string? dept, string? managerId)
    {
        var cid = await CompanyId();
        if (!Roles.Contains(role) || !await ValidMgr(managerId, cid)) return BadRequest();

        var u = new AppUser { UserName = email, Email = email, FullName = name, CompanyId = cid, Department = dept, ManagerId = managerId };
        var res = await um.CreateAsync(u, password);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return await Form(u, role);
        }
        await um.AddToRoleAsync(u, role);
        return RedirectToAction("Index");
    }

    public async Task<IActionResult> Edit(string id)
    {
        var u = await Staff(id);
        return u == null ? NotFound() : await Form(u, (await um.GetRolesAsync(u))[0]);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, string name, string role, string? dept, string? managerId)
    {
        var u = await Staff(id);
        if (u == null) return NotFound();
        if (!Roles.Contains(role) || !await ValidMgr(managerId, u.CompanyId, id)) return BadRequest();

        u.FullName = name;
        u.Department = dept;
        u.ManagerId = managerId;
        await um.RemoveFromRolesAsync(u, await um.GetRolesAsync(u));
        await um.AddToRoleAsync(u, role);
        await um.UpdateAsync(u);
        await um.UpdateSecurityStampAsync(u);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> Deactivate(string id)
    {
        var u = await Staff(id);
        if (u == null) return NotFound();
        await db.Users.Where(x => x.ManagerId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ManagerId, u.ManagerId));
        u.Active = false;
        await um.UpdateAsync(u);
        await um.UpdateSecurityStampAsync(u);
        return RedirectToAction("Index");
    }

    async Task<int> CompanyId() => (await um.GetUserAsync(User))!.CompanyId;

    async Task<AppUser?> Staff(string id)
    {
        var cid = await CompanyId();
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == cid);
        return u != null && !await um.IsInRoleAsync(u, "Admin") ? u : null;
    }

    async Task<bool> ValidMgr(string? mgr, int cid, string? self = null) =>
        mgr == null || (mgr != self
            && await db.Users.AnyAsync(x => x.Id == mgr && x.CompanyId == cid && x.Active)
            && (self == null || !(await h.Downstream(self, cid)).Contains(mgr)));

    async Task<IActionResult> Form(AppUser u, string? role = null)
    {
        var cid = await CompanyId();
        var staff = await db.Users.Where(x => x.CompanyId == cid && x.Active && x.Id != u.Id).ToListAsync();
        ViewBag.Mgrs = new SelectList(staff, "Id", "FullName", u.ManagerId);
        ViewBag.Role = role;
        return View("Form", u);
    }
}
