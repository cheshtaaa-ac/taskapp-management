
using Microsoft.EntityFrameworkCore;
using TaskApp.Data;
using TaskApp.Models;

namespace TaskApp.Services;

public class Hierarchy(Db db)
{
    public async Task<List<string>> Assignable(AppUser me, IList<string> roles)
    {
        var team = db.Users.Where(u => u.CompanyId == me.CompanyId && u.Active);
        if (roles.Contains("Admin")) return await team.Select(u => u.Id).ToListAsync();
        if (roles.Contains("TeamLead")) return await team.Where(u => u.ManagerId == me.Id).Select(u => u.Id).ToListAsync();
        return roles.Contains("Manager") ? [.. await Downstream(me.Id, me.CompanyId)] : [];
    }

    public async Task<HashSet<string>> Downstream(string id, int companyId)
    {
        var all = await db.Users.Where(u => u.CompanyId == companyId && u.Active)
            .Select(u => new { u.Id, u.ManagerId }).ToListAsync();
        var seen = new HashSet<string>();
        var q = new Queue<string>([id]);
        while (q.TryDequeue(out var p))
            foreach (var u in all.Where(u => u.ManagerId == p && seen.Add(u.Id)))
                q.Enqueue(u.Id);
        return seen;
    }

    public IQueryable<WorkTask> Visible(AppUser me, List<string> team) =>
    db.Tasks.Where(t => t.CompanyId == me.CompanyId
        && (t.CreatorId == me.Id || t.AssigneeId == me.Id || team.Contains(t.AssigneeId)));
}
