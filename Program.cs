using HCMSys;
using HCMSys.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Configure logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Add services to the container
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

builder.Services.AddAuthorization();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(1); // Set session timeout to 1 hour
    options.Cookie.HttpOnly = true; // Prevent client-side script access to the cookie
    options.Cookie.IsEssential = true; // Make the session cookie essential
});

var app = builder.Build();

// Configure middleware
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage(); // Show exception details in development
}
else
{
    app.UseExceptionHandler("/Home/Error"); // Standard error handling
    app.UseHsts(); // Use HTTP Strict Transport Security
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// Shared attachment component assets and configuration.
var attachmentConfigPath = Path.Combine(
    app.Environment.ContentRootPath,
    "CommonConfig",
    "AttachmentConfig"
);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(attachmentConfigPath),
    RequestPath = "/common-attachment"
});
app.UseSession();
app.UseRouting();
app.UseAuthentication(); // Important: Authentication before Authorization
app.UseAuthorization();

// Custom middleware for cache control
app.Use(async (context, next) =>
{
    context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
    context.Response.Headers["Pragma"] = "no-cache";
    context.Response.Headers["Expires"] = "0"; // Expired immediately
    await next();
});

// Map default routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.MapRazorPages(); // Map Razor pages

app.Run(); // Start the application
