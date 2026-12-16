using HRSystem.Components;
using HRSystem.Data;
using HRSystem.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContextFactory<HrDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Hr") ?? "Data Source=hr.db"));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<EmployeeService>();
builder.Services.AddScoped<DepartmentService>();
builder.Services.AddScoped<LeaveService>();
builder.Services.AddScoped<RecruitingService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<AppEvents>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<HrDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await SeedData.InitializeAsync(db, DateOnly.FromDateTime(DateTime.Today));
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

