using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Infrastructure;
using UretimTakibi.Web.Authentication;
using UretimTakibi.Web.Integration;

const string reportingCommand = "--refresh-reporting";
var refreshReporting = args.Contains(reportingCommand, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != reportingCommand).ToArray());
var connectionString = builder.Configuration.GetConnectionString("Production")
    ?? throw new InvalidOperationException("ConnectionStrings:Production ayarı gerekli.");

builder.Services.AddDbContext<ProductionDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IProductionRepository, SqlProductionRepository>();
builder.Services.AddScoped<ProductionService>();
builder.Services.AddScoped<IErpOrderRepository, SqlErpOrderRepository>();
builder.Services.AddScoped<ErpOrderIntakeService>();
builder.Services.AddScoped<IShiftSchedulingRepository, SqlShiftSchedulingRepository>();
builder.Services.AddScoped<ShiftSchedulingService>();
builder.Services.AddScoped<IShiftOeeRepository, SqlShiftOeeRepository>();
builder.Services.AddScoped<ShiftOeeService>();
builder.Services.AddScoped<IReportingSnapshotRepository, SqlReportingSnapshotRepository>();
builder.Services.AddScoped<ReportingRefreshService>();
builder.Services.AddScoped<IQualityRepository, SqlQualityRepository>();
builder.Services.AddScoped<QualityService>();
builder.Services.AddScoped<IQualityImpactRepository, SqlQualityImpactRepository>();
builder.Services.AddScoped<QualityImpactService>();
builder.Services.AddScoped<ICompanyRepository, SqlCompanyRepository>();
builder.Services.AddScoped<CompanyService>();
builder.Services.AddScoped<IProductRepository, SqlProductRepository>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<IStockRepository, SqlStockRepository>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<IPurchasingRepository, SqlPurchasingRepository>();
builder.Services.AddScoped<PurchasingService>();
builder.Services.AddScoped<ISalesRepository, SqlSalesRepository>();
builder.Services.AddScoped<SalesService>();
builder.Services.AddScoped<IMrpRepository, SqlMrpRepository>();
builder.Services.AddScoped<MrpService>();
builder.Services.AddScoped<IMaterialPlanningRepository, SqlMaterialPlanningRepository>();
builder.Services.AddScoped<MaterialPlanningService>();
builder.Services.AddScoped<IFinanceRepository, SqlFinanceRepository>();
builder.Services.AddScoped<FinanceService>();
builder.Services.AddScoped<IDashboardRepository, SqlDashboardRepository>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddSingleton(TimeProvider.System);
ErpDispatch.Configure(builder.Services, builder.Configuration);
builder.Services.AddIdentity<IdentityUser, IdentityRole>().AddEntityFrameworkStores<ProductionDbContext>();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ErpKeyAuthentication>(ErpKeyAuthentication.SchemeName, _ => { });
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/oturum";
    options.AccessDeniedPath = "/oturum/yetki-yok";
});
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var app = builder.Build();
if (refreshReporting)
{
    await using var scope = app.Services.CreateAsyncScope();
    var result = await scope.ServiceProvider.GetRequiredService<ReportingRefreshService>()
        .RefreshAsync(app.Lifetime.ApplicationStopping);
    Console.WriteLine(result.Published
        ? $"Raporlama verisi yayımlandı. Vardiya sayısı {result.ShiftCount}."
        : "Daha yeni bir raporlama yenilemesi yayımlandı.");
    return;
}
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Demo:Seed"))
{
    var password = app.Configuration["Demo:Password"]
        ?? throw new InvalidOperationException("Demo:Password ayarı gerekli.");
    await using var scope = app.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    await DemoData.InitializeAsync(services.GetRequiredService<ProductionDbContext>(),
        services.GetRequiredService<RoleManager<IdentityRole>>(),
        services.GetRequiredService<UserManager<IdentityUser>>(), password, app.Lifetime.ApplicationStopping);
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
