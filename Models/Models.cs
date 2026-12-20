
using Microsoft.AspNetCore.Identity;

namespace TaskApp.Models;

public class Company
{
    public int Id { get; set; }
    public string Gstin { get; set; } = "";
    public string LegalName { get; set; } = "";
    public string? TradeName { get; set; }
    public string? Status { get; set; }
    public string? Address { get; set; }
    public DateTime FetchedAt { get; set; }
    public string FetchSource { get; set; } = "";
}

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public int CompanyId { get; set; }
    public Company? Company { get; set; }
    public string? ManagerId { get; set; }
    public AppUser? Manager { get; set; }
    public string? Department { get; set; }
    public bool Active { get; set; } = true;
}

public class WorkTask
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Details { get; set; }
    public string Status { get; set; } = "Todo";
    public string Priority { get; set; } = "Medium";
    public DateTime Due { get; set; }
    public int CompanyId { get; set; }
    public string CreatorId { get; set; } = "";
    public string AssigneeId { get; set; } = "";
    public AppUser? Creator { get; set; }
    public AppUser? Assignee { get; set; }
}
