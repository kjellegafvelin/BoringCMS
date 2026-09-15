# BoringCMS

A small, modular Markdown CMS for ASP.NET Core. BoringCMS compiles Markdown content to SQLite at build time and serves it through runtime services and configurable endpoint routes.

The repository contains:

- `GeekProject.BoringCms`: runtime services, blog and docs stores, read-only SQLite storage, options, view models, and configurable endpoint routes.
- `GeekProject.BoringCms.Tools`: build-time Markdown compiler, front matter parser, slug generation, HTML rendering, asset copying, and SQLite generation.
- `samples/GeekProject.BoringCms.Sample`: a working ASP.NET Core application with sample blog and documentation content.

## Requirements

- .NET 10 SDK

## Run the sample

```powershell
dotnet run --project samples/GeekProject.BoringCms.Sample
```

Open the URL printed by ASP.NET Core. The sample exposes:

- `/`: home page
- `/blog`: blog index (paged with `?page=N&pageSize=N`)
- `/blog/<slug>`: individual blog posts
- `/docs`: documentation index
- `/docs/<path>`: documentation pages

The sample build compiles Markdown from `samples/GeekProject.BoringCms.Sample/content/` into `site.db` and copies content assets into `wwwroot/`.

## Add BoringCMS to an application

Install both packages in the consuming ASP.NET Core application:

```powershell
dotnet add package GeekProject.BoringCms
dotnet add package GeekProject.BoringCms.Tools
```

`GeekProject.BoringCms` provides runtime services, storage, view models, and route mapping. The consuming application must register MVC and provide controllers and Razor views. `GeekProject.BoringCms.Tools` is imported by MSBuild and compiles the application's `content/` directory into `site.db` and `wwwroot/` assets during build and publish. The compiler is not deployed as an application runtime dependency.

Register the CMS services and enabled modules:

```csharp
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
app.MapControllerRoute("home", "", new { controller = "Home", action = "Index" });
app.MapBoringCms();

app.Run();
```

`AddBlog()` and `AddDocs()` are opt-in. `MapBoringCms()` registers only the modules that have been enabled.

The build-time defaults can be changed with `BoringCmsContentRoot`, `BoringCmsDatabasePath`, `BoringCmsWwwrootPath`, `BoringCmsBlogPath`, and `BoringCmsDocsPath` MSBuild properties. Keep the build-time blog and docs paths aligned with `BlogOptions.Path` and `DocsOptions.Path`. Use `-p:CmsRebuild=true` when a local rebuild must remove records or assets left by deleted content.

For example, configure custom route prefixes in the application project:

```xml
<PropertyGroup>
  <BoringCmsBlogPath>/news</BoringCmsBlogPath>
  <BoringCmsDocsPath>/manual</BoringCmsDocsPath>
</PropertyGroup>
```

Then use the same values at runtime:

```csharp
builder.Services
	.AddBoringCms()
	.AddBlog(options => options.Path = "/news")
	.AddDocs(options => options.Path = "/manual");
```

## Content structure

Blog content uses the year, month, and day directories to determine its publish date. The directory is not included in the URL:

```text
content/
└── blog/
	└── 2026/
		└── 08/
			└── 14/
				├── hello-world.md
				└── assets/
					└── image.png
```

This produces `/blog/hello-world`. Blog front matter requires `title`; `description`, `slug`, `draft`, and `tags` are optional:

```yaml
---
title: Hello, world
description: A short introduction to the post
slug: hello-world
draft: false
tags:
  - cms
  - dotnet
---

Markdown content goes here.
```

Documentation content maps its directory structure to the URL and uses `index.md` for the directory page:

```text
content/
└── docs/
	├── index.md
	└── getting-started/
		├── index.md
		└── installation.md
```

This produces `/docs`, `/docs/getting-started`, and `/docs/getting-started/installation`. Documentation supports the optional `order` front matter field for sibling navigation; entries without an order are sorted alphabetically.

Blog posts and documentation nodes expose descriptions of up to 200 characters. When `description` is omitted from front matter, the compiler derives it from the first rendered paragraph and truncates it with an ellipsis when needed.

Blog tags are YAML sequences. Tags are de-duplicated case-insensitively within a post, and the first authored spelling is used for display. Consuming applications can call `IBlogStore.GetPostsByTagsAsync(tags, count)` to retrieve up to `count` newest visible posts matching any supplied tag. `count` must be between 1 and `BlogOptions.MaxPageSize`; drafts and future posts follow the same visibility rules as the paged blog query. `IBlogStore.GetAllTagsAsync()` returns the distinct tags used by visible posts in alphabetical order.

Keep assets in an `assets/` directory next to their Markdown source. The compiler copies them to `wwwroot/assets/` and rewrites relative Markdown links.

Links to Markdown sources beginning with `content/` are rewritten to their public routes. For example, `content/blog/2026/08/14/hello-world.md` becomes `/blog/hello-world`, and `content/docs/getting-started/installation.md` becomes `/docs/getting-started/installation`. Configured route prefixes and front-matter slugs are respected.

## Compiler diagnostics

Compilation failures produce one UTF-8 diagnostic on stderr using MSBuild's standard format:

```text
C:\site\content\docs\index.md(3,1): error BCG001: Invalid YAML front matter: ...
```

The package's MSBuild targets recognize the diagnostic as a build error, including its source file and available line/column for Visual Studio's Build Error List. MSBuild can also report `MSB3073` for the nonzero exit; the `BCG` entry contains the actionable cause. Paths containing spaces, parentheses, and Unicode are preserved without diagnostic-path quoting or escaping.

| Code | Meaning |
| --- | --- |
| `BCG001` | YAML syntax or deserialization error |
| `BCG002` | Invalid front matter, metadata, or content structure |
| `BCG003` | File access or output-storage failure |
| `BCG004` | Invalid CLI arguments or paths |
| `BCG999` | Unexpected compiler failure |

Locations are one-based Markdown positions, including the opening `---` line. YAML syntax errors use the problem mark (or the scanner position when the parser supplies no mark). Some errors identify the detection point rather than the original mistake. Metadata validation has no field locations and reports only the file. Control characters are flattened in messages; filenames containing control characters are displayed with a tool-level origin instead of a clickable path.

Front matter uses spaces for YAML indentation, not tabs. `title` must be a nonblank string. A present `slug` must be a nonblank string; a present `description` must be a string of at most 200 characters (blank descriptions retain automatic generation). `draft` accepts true/false, and `order` accepts a 32-bit integer, including their quoted forms. Invalid present values and null scalar fields now fail instead of silently defaulting or being converted to strings. `tags` must contain nonblank strings; omitted or null tags remain empty. Absent `draft` and `order` retain their existing defaults. Unknown fields are unchanged.

The CLI returns `0` on success, `1` on compilation failure, and `2` on usage errors. For troubleshooting, append `--verbose` to the tool invocation:

```powershell
dotnet path/to/GeekProject.BoringCms.Tools.dll --content-root . --verbose
```

Normal output omits stack traces. Verbose output adds a JSON-escaped exception chain on stdout, with colons escaped to prevent additional MSBuild error recognition. Direct compiler callers receive `CmsCompilationException` with code, file, optional location, and the original exception chain where applicable.

Failed compilation removes its incomplete database so a later incremental build retries. Existing generated output is not restored; if cleanup fails due to a lock or permissions, resolve that problem and remove the incomplete database before rebuilding.

## Configuration

The main options are:

| Option | Default | Purpose |
| --- | --- | --- |
| `BoringCmsOptions.DatabasePath` | `site.db` | Compiled SQLite database path |
| `BoringCmsOptions.WwwrootPath` | `wwwroot` | Compiled asset output directory |
| `BoringCmsOptions.IncludeDrafts` | `false` | Include drafts in runtime queries and navigation |
| `BlogOptions.Path` | `/blog` | Blog route prefix |
| `BlogOptions.DefaultPageSize` | `10` | Number of posts shown when `pageSize` is omitted |
| `BlogOptions.MaxPageSize` | `100` | Maximum accepted `pageSize` value |
| `DocsOptions.Path` | `/docs` | Documentation route prefix |

The host application owns the MVC controllers and Razor views. This keeps the runtime package focused on compiled content access and lets each application choose its own layout and presentation.

The sample blog index accepts `page` and `pageSize` query parameters. `pageSize` defaults to `BlogOptions.DefaultPageSize` and cannot exceed `BlogOptions.MaxPageSize`. Invalid values and pages beyond the final page return `404`; page 1 remains valid when there are no published posts. Consuming applications can use the paged `IBlogStore` method with their own controllers and views.

Drafts are intended for development preview. Enable them only in a development environment; they are excluded from public access and navigation by default.

## Development commands

```powershell
# Build the solution
dotnet build GeekProject.BoringCms.slnx

# Run all tests
dotnet test GeekProject.BoringCms.slnx

# Force a local content rebuild when records or assets were removed
dotnet build -p:CmsRebuild=true

# Publish the sample
dotnet publish samples/GeekProject.BoringCms.Sample

# Validate package consumption from a clean temporary application
dotnet clean src/GeekProject.BoringCms.Tools/GeekProject.BoringCms.Tools.csproj -c Release
dotnet build src/GeekProject.BoringCms.Tools/GeekProject.BoringCms.Tools.csproj -c Release --no-restore
pwsh -NoProfile -File tests/PackageConsumerSmoke.ps1
```

Build and publish output includes the immutable compiled `site.db` and compiled assets. The compiler/tools project is a build-time dependency and is not required as an application runtime dependency.