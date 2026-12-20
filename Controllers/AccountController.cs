
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskApp.Data;
using TaskApp.Models;
using TaskApp.Services;

namespace TaskApp.Controllers;

public class AccountController(
    Db db,
    UserManager<AppUser> um,
    SignInManager<AppUser> sm,
    IGstLookup gst,
    Mailer mail) : Controller
{
    static readonly Regex Fmt = new(@"^\d{2}[A-Z]{5}\d{4}[A-Z][1-9A-Z]Z[0-9A-Z]$");

    public IActionResult Register() => View();

    [HttpPost]
    public async Task<IActionResult> Lookup(string gstin, string captcha)
    {
        gstin = gstin.Trim().ToUpper();

        if (!Fmt.IsMatch(gstin))
            return Fail("Invalid GSTIN format");

        if (await db.Companies.AnyAsync(c => c.Gstin == gstin))
            return Fail("This company is already registered");

        try
        {
            var info = await gst.Lookup(gstin, captcha);
            HttpContext.Session.SetString("gst", JsonSerializer.Serialize(info));
            return View("Review", info);
        }
        catch (GstException e)
        {
            return Fail(e.Message);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(string name, string email, string password)
    {
        var json = HttpContext.Session.GetString("gst");

        if (json == null)
            return RedirectToAction("Register");

        var g = JsonSerializer.Deserialize<GstInfo>(json)!;

        var company = new Company
        {
            Gstin = g.Gstin,
            LegalName = g.LegalName,
            TradeName = g.TradeName,
            Status = g.Status,
            Address = g.Address,
            FetchSource = g.Source,
            FetchedAt = DateTime.UtcNow
        };

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = name,
            Company = company
        };

        var res = await um.CreateAsync(user, password);

        if (!res.Succeeded)
        {
            foreach (var e in res.Errors)
                ModelState.AddModelError("", e.Description);

            return View("Review", g);
        }

        await um.AddToRoleAsync(user, "Admin");
        HttpContext.Session.Remove("gst");
        await sm.SignInAsync(user, false);

        return RedirectToAction("Index", "Home");
    }

    public IActionResult Login() => View();

    [HttpPost]
    public async Task<IActionResult> Login(string email, string password)
    {
        var u = await um.FindByEmailAsync(email);

        if (u is { Active: true } &&
            (await sm.PasswordSignInAsync(u, password, false, false)).Succeeded)
            return RedirectToAction("Index", "Home");

        ModelState.AddModelError("", "Wrong email or password");
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await sm.SignOutAsync();
        return RedirectToAction("Login");
    }

    // Forgot password
    public IActionResult Forgot() => View();

    [HttpPost]
    public async Task<IActionResult> Forgot(string email)
    {
        var u = await um.FindByEmailAsync(email);

        if (u is { Active: true })
        {
            var token = await um.GeneratePasswordResetTokenAsync(u);

            var link = Url.Action(
                "Reset",
                "Account",
                new { email, token },
                Request.Scheme);

            await mail.Send(
                email,
                "Reset your password",
                $"Use this link to reset your password: {link}");
        }

        return View("Sent");
    }

    // Open reset link
    public IActionResult Reset(string email, string token)
    {
        ViewBag.Email = email;
        ViewBag.Token = token;
        return View();
    }

    // Save new password
    [HttpPost]
    public async Task<IActionResult> Reset(
        string email, string token, string password)
    {
        var u = await um.FindByEmailAsync(email);

        var res = u == null
            ? IdentityResult.Failed(new IdentityError
                { Description = "This reset link is not valid" })
            : await um.ResetPasswordAsync(u, token, password);

        if (res.Succeeded)
            return RedirectToAction("Login");

        foreach (var e in res.Errors)
            ModelState.AddModelError("", e.Description);

        ViewBag.Email = email;
        ViewBag.Token = token;
        return View();
    }

    IActionResult Fail(string msg)
    {
        ModelState.AddModelError("", msg);
        return View("Register");
    }
}
