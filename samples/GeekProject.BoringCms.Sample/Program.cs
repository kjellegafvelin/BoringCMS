using GeekProject.BoringCms.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services
	.AddBoringCms(options =>
	{
		options.DatabasePath = "site.db";
		options.WwwrootPath = "wwwroot";
		options.IncludeDrafts = builder.Environment.IsDevelopment();
	})
	.AddBlog()
	.AddDocs();

var app = builder.Build();

app.UseStaticFiles();
app.MapControllerRoute("sample-home", "", new { controller = "Home", action = "Index" });
app.MapBoringCms();


app.Run();
