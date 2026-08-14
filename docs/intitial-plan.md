This describes a **small, modular ASP.NET Core CMS framework** (`GeekProject.BoringCms`), with Markdown as the source format, SQLite as the compiled content store, and Razor views owned by the consuming web application.

> Naming note: identifiers use .NET PascalCase for the acronym (`BoringCms`). The product/repo brand is "BoringCMS". Swap to the literal `BoringCMS` casing if preferred.

# Resolved design decisions

These choices are settled and drive the phases below:

* **Publish date** — derived from the blog directory `content/blog/<yyyy>/<MM>/<dd>/`.
* **Last-modified date** — read from Git (last commit that touched the file). CI must checkout full history (`fetch-depth: 0`); a filesystem-mtime fallback is used when Git history is unavailable.
* **URL composition** — the database stores only the slug (blog) or relative path (docs). The full URL is composed at runtime from the configured `Path` option, so mount points stay configurable.
* **Assets** — images live in an `assets/` folder next to the `.md` file. The compiler copies them into `<wwwroot>/assets/...` and rewrites relative links. The wwwroot target is configurable via an option.
* **Deletions** — treated as a dev-only concern. CI/CD builds from a clean tree, so orphan records can't occur in production; locally, `-p:CmsRebuild=true` clears them.
* **Raw HTML trust** — decided up front in Phase 4 (content authors are trusted repo contributors), and Markdig is configured accordingly.
* **Schema versioning** — the compiled database carries a schema-version stamp; the runtime checks compatibility and fails fast on mismatch.
* **Hosting** — the runtime ships as a **Razor Class Library** with thin MVC controllers. App views override packaged defaults via view-engine precedence; a minimal overridable default `_Layout` ships for zero-config first run; a `UseDefaultViews` option disables packaged views entirely.
* **Drafts** — a dev-only "include drafts" mode compiles drafts but only serves/navigates them when explicitly enabled.
* **SQLite runtime** — `Microsoft.Data.Sqlite` with `Mode=ReadOnly` and a shared, pooled connection.

# Implementation plan

## Phase 1 — Establish the solution structure

Create a solution roughly like:

```text
GeekProject.BoringCms.sln
│
├── src/
│   ├── GeekProject.BoringCms/          (Razor Class Library)
│   │   ├── Blog/
│   │   ├── Docs/
│   │   ├── Content/
│   │   ├── Storage/
│   │   ├── Hosting/
│   │   └── Views/                      (default, overridable Razor views)
│   │
│   └── GeekProject.BoringCms.Tools/
│       ├── Compiler/
│       └── MSBuild/
│
└── tests/
    ├── GeekProject.BoringCms.Tests/
    └── GeekProject.BoringCms.Tools.Tests/
```

I'd initially keep this to **two projects**, not five or ten.

### `GeekProject.BoringCms`

Runtime NuGet package, shipped as a **Razor Class Library** so it can carry default (overridable) views and controllers.

Responsible for:

* ASP.NET Core integration (MVC controllers + RCL views)
* Blog runtime
* Docs runtime
* SQLite access (read-only)
* routing (route prefixes composed from options)
* view models
* configuration
* common interfaces

### `GeekProject.BoringCms.Tools`

Build-time NuGet package.

Responsible for:

* discovering Markdown
* parsing front matter
* generating slugs
* Markdown → HTML
* copying/rewriting assets into wwwroot
* compiling Blog content
* compiling Docs content
* generating SQLite
* MSBuild integration

---

# Phase 2 — Define the content formats

Establish the filesystem conventions first.

### Blog

```text
content/
└── blog/
    ├── 2025/
    │   ├── 11/
    │   │   └── my-post.md
    │   └── 12/
    │       └── another-post.md
    └── 2026/
        └── 08/
            └── latest-post.md
```

The directory structure is **organizational only**.

The resulting URL is:

```text
/blog/my-post
```

not:

```text
/blog/2025/11/my-post
```

### Docs

```text
content/
└── docs/
    ├── getting-started/
    │   ├── index.md
    │   ├── installation.md
    │   └── configuration.md
    │
    └── concepts/
        ├── index.md
        └── architecture.md
```

The directory structure defines the docs hierarchy.

```text
/docs/getting-started
/docs/getting-started/installation
/docs/concepts
/docs/concepts/architecture
```

---

# Phase 3 — Define front matter

Keep it small.

### Blog

```yaml
---
title: Building a Minimal CMS
slug: minimal-cms
draft: false
---
```

Only `slug` and `draft` need to be optional. **There is no `date` field** — the publish date comes from the directory, and the last-modified date comes from Git.

Rules:

```text
title
    required

slug
    optional
    ↓
    generated from filename

draft
    optional
    ↓
    false

publish date
    ↓
    content/blog/<yyyy>/<MM>/<dd>/

last-modified date
    ↓
    Git last-commit date (fallback: file mtime)
```

### Docs

Same basic format:

```yaml
---
title: Installation
slug: installation
draft: false
order: 10
---
```

`order` is useful for docs navigation.

I'd make it optional:

```text
order specified
    ↓
use order

otherwise
    ↓
alphabetical
```

---

# Phase 4 — Build the common compiler infrastructure

Create:

```csharp
IMarkdownRenderer
IFrontMatterParser
ISlugGenerator
```

For example:

```csharp
public interface IMarkdownRenderer
{
    string Render(string markdown);
}
```

Use Markdig underneath.

### Raw HTML trust decision (settled here, not in Phase 14)

Content authors are trusted repo contributors, so **raw HTML in Markdown is allowed** and passed through by Markdig. Because the trust boundary is the pull request (not runtime user input), the runtime can use `@Html.Raw` on compiled HTML safely. If untrusted content is ever introduced, add a sanitizer (e.g. Ganss.Xss) at compile time before this assumption holds. Record this decision explicitly so it isn't silently violated later.

Then:

```csharp
public interface ISlugGenerator
{
    string Generate(string value);
}
```

Write tests for slug generation early.

Examples:

```text
"My First Post"
    → "my-first-post"

"C# Tips & Tricks"
    → "csharp-tips-tricks"

"Hello, World!"
    → "hello-world"
```

Also test duplicate and invalid slugs.

---

# Phase 5 — Implement the Blog compiler

Create a `BlogCompiler`.

Responsibilities:

1. Find `content/blog/**/*.md`
2. Read front matter
3. Determine title
4. Determine slug
5. Determine draft state
6. Derive `PublishedAt` from the `<yyyy>/<MM>/<dd>/` directory
7. Derive `UpdatedAt` from Git last-commit date (fallback: file mtime)
8. Copy `assets/` next to the file into `<wwwroot>/assets/...` and rewrite relative links
9. Render Markdown → HTML
10. Write the blog record to SQLite (store the **slug**, not a full URL)

Example:

```text
content/blog/2026/08/14/building-a-cms.md
```

becomes:

```text
Type: Blog
SourcePath: blog/2026/08/14/building-a-cms.md
Slug: building-a-cms
Title: Building a CMS
Draft: false
PublishedAt: 2026-08-14
UpdatedAt: <git last-commit date>
Html: ...
```

The full URL (`/blog/building-a-cms`) is **not** stored — it is composed at runtime from the configured blog `Path` plus the slug.

---

# Phase 6 — Implement the Docs compiler

This deserves its own compiler because the rules are different.

Given:

```text
docs/
├── getting-started/
│   ├── index.md
│   ├── installation.md
│   └── configuration.md
│
└── api/
    ├── index.md
    └── content.md
```

construct a tree:

```text
Docs
├── Getting Started
│   ├── Installation
│   └── Configuration
│
└── API
    └── Content
```

Important rules:

* `index.md` represents the directory
* `index.md` has no `/index` URL
* folders determine hierarchy
* `slug` can override the filename
* `order` controls sibling ordering
* drafts are excluded from public navigation
* duplicate paths are compiler errors
* `assets/` folders are copied into `<wwwroot>/assets/...` with relative links rewritten (same as Blog)
* store the **relative path** (not a full URL); the docs `Path` prefix is applied at runtime

I'd have the compiler **fail the build** for structural problems rather than silently doing something surprising.

---

# Phase 7 — Design the SQLite schema

I'd use separate tables because Blog and Docs have different semantics.

### Meta

A single-row table stamping the schema version so the runtime can fail fast on mismatch:

```text
SchemaVersion
CompiledAt
```

### BlogPosts

```text
Id
SourcePath
Slug            (no full URL — composed at runtime)
Title
Html
IsDraft
PublishedAt     (from directory)
UpdatedAt       (from Git)
CreatedAt
```

### DocsNodes

```text
Id
SourcePath
ParentId
Slug
RelativePath    (no full URL — composed at runtime)
Title
Html
IsDraft
SortOrder
UpdatedAt       (from Git)
```

Potentially:

```text
IsIndex
```

although if a docs node always represents its directory's `index.md`, you may not need it.

I'd also put unique constraints on:

```text
BlogPosts.Slug
```

and the appropriate docs path/node relationships.

---

# Phase 8 — Make the compiler incremental

This should happen through MSBuild rather than custom timestamp logic.

The Tools package adds an MSBuild target:

```text
Markdown files
       ↓
    Inputs
       │
       ▼
    site.db
       │
       ▼
    Output
```

If:

```text
site.db newer than all Markdown files
```

skip compilation.

If:

```text
any Markdown newer than site.db
```

compile.

Also provide:

```bash
dotnet build -p:CmsRebuild=true
```

to force regeneration.

I'd initially rebuild the **entire database** whenever any content changes. Don't optimize individual records until you've measured that it's necessary.

### Deletions are a dev-only concern

Timestamp-based incrementality can't detect a deleted Markdown file (the remaining inputs are all older than `site.db`), which would leave an orphan record. This only matters on a developer machine — CI/CD builds from a clean checkout with no pre-existing `site.db`, so production is never affected. Locally, `-p:CmsRebuild=true` clears orphans. No manifest tracking is needed.

---

# Phase 9 — Build the Tools NuGet package

Package the compiler as:

```text
GeekProject.BoringCms.Tools
```

The package should contain the MSBuild integration and compiler, but **not expose the compiler as a runtime assembly**.

Conceptually:

```text
GeekProject.BoringCms.Tools
├── build/
│   ├── GeekProject.BoringCms.Tools.props
│   └── GeekProject.BoringCms.Tools.targets
│
└── tools/
    └── GeekProject.BoringCms.Compiler.dll
```

The consumer gets:

```xml
<PackageReference Include="GeekProject.BoringCms.Tools"
                  Version="1.0.0"
                  PrivateAssets="all" />
```

The tools run during build/publish but don't become part of the deployed application.

---

# Phase 10 — Implement runtime storage

In `GeekProject.BoringCms`, create:

```csharp
IBlogStore
IDocsStore
```

For example:

```csharp
public interface IBlogStore
{
    Task<BlogPost?> GetPostAsync(string slug);
    Task<IReadOnlyList<BlogPost>> GetPostsAsync();
}
```

and:

```csharp
public interface IDocsStore
{
    Task<DocsNode?> GetNodeAsync(string path);
    Task<DocsNavigation> GetNavigationAsync();
}
```

The implementations use `Microsoft.Data.Sqlite` opened with `Mode=ReadOnly` over a shared, pooled connection (the DB is immutable at runtime, so a single cached connection serves all requests efficiently).

On startup, verify the `Meta.SchemaVersion` matches the runtime's expected version and fail fast otherwise.

Critically, the runtime is **read-only**. The Markdown compiler owns database creation.

---

# Phase 11 — Implement `AddBoringCms`

Start with:

```csharp
builder.Services.AddBoringCms();
```

This registers common infrastructure:

```text
read-only SQLite connection
Markdown-related abstractions
CMS configuration
common services
```

Then modules are explicitly enabled, with per-module options:

```csharp
builder.Services
    .AddBoringCms(options =>
    {
        options.WwwrootPath = "wwwroot";   // asset output target
        options.IncludeDrafts = false;     // dev-only draft preview
    })
    .AddBlog(options =>
    {
        options.Path = "/blog";            // runtime URL prefix
    })
    .AddDocs(options =>
    {
        options.Path = "/docs";
        options.UseDefaultViews = true;    // set false for bring-your-own views
    });
```

No `AddBlog()` means no Blog functionality.

No `AddDocs()` means no Docs functionality.

A matching `app.MapBoringCms()` registers the controller routes, building each route pattern from the configured `Path` options so the URL prefix stays runtime-configurable.

---

# Phase 12 — Implement Blog runtime

`AddBlog()` should register:

* `IBlogStore`
* blog options
* `BlogController` (thin MVC controller in the RCL)
* blog view model
* blog services

The route pattern is built from `options.Path`:

```text
{blogPath}            → index
{blogPath}/{slug}     → post
```

A request:

```text
/blog/my-first-post
```

does:

```text
Route ({blogPath}/{slug})
  ↓
BlogController
  ↓
IBlogStore
  ↓
SQLite (read-only)
  ↓
BlogPost
  ↓
BlogPostViewModel   (URL composed from options.Path + slug)
  ↓
View()
```

Draft posts return 404 for normal public requests, **unless** `IncludeDrafts` is enabled (dev-only preview).

---

# Phase 13 — Implement Docs runtime

`AddDocs()` registers:

* `IDocsStore`
* docs options
* `DocsController` (thin MVC controller in the RCL)
* docs navigation
* docs view models

The route pattern is built from `options.Path`, using a catch-all for the hierarchy:

```text
{docsPath}            → docs root (docs/index.md)
{docsPath}/{**path}   → nested page
```

A request:

```text
/docs/getting-started/installation
```

does:

```text
Route ({docsPath}/{**path})
  ↓
DocsController
  ↓
IDocsStore
  ↓
SQLite (read-only)
  ↓
DocsNode
  ↓
DocsPageViewModel   (navigation URLs composed from options.Path)
  ↓
View()
```

The view model should include the navigation tree required by the docs layout. Drafts are excluded from navigation and return 404 unless `IncludeDrafts` is enabled.

---

# Phase 14 — Integrate Razor rendering

The CMS ships default views inside the RCL, but the consuming application can **override any view** by placing a file at the same location — MVC's view engine checks the host application's view locations before the RCL's, so app files win automatically with no configuration.

The consuming application may own:

```text
Views/
├── Blog/
│   ├── Index.cshtml
│   └── Post.cshtml
│
├── Docs/
│   ├── Page.cshtml
│   └── Index.cshtml
│
└── Shared/
    └── _Layout.cshtml
```

The CMS provides models.

For example:

```csharp
public class BlogPostViewModel
{
    public string Title { get; init; } = "";
    public string Html { get; init; } = "";
    public string Url { get; init; } = "";      // composed from options.Path + slug
    public DateTime? PublishedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
```

The application decides how that becomes HTML.

Use:

```razor
@Html.Raw(Model.Html)
```

for the already-rendered Markdown HTML. This is safe here **only because** the raw-HTML trust boundary was settled in Phase 4 (trusted authors, compile-time content). Don't reintroduce untrusted content without adding a compile-time sanitizer.

---

# Phase 15 — Default Razor views

For a good developer experience, the RCL provides default views **and a minimal, overridable default `_Layout`**, so a brand-new app renders with zero extra files.

The consuming app can simply run:

```csharp
builder.Services
    .AddBoringCms()
    .AddBlog()
    .AddDocs();
```

and get a working site immediately.

But if they add:

```text
Views/Blog/Post.cshtml
```

or their own `Views/Shared/_Layout.cshtml`, the application view overrides the default automatically.

That gives you:

```text
Default CMS UI (RCL views + default _Layout)
       ↓
override per-file when needed
       ↓
Application UI
```

Teams that want to force their own views entirely can opt out with:

```csharp
.AddBlog(o => o.UseDefaultViews = false)
```

without forcing users to start by creating templates.

---

# Phase 16 — Publish integration

Make sure:

```bash
dotnet publish
```

produces:

```text
publish/
├── MySite.dll
├── GeekProject.BoringCms.dll
├── site.db                  (content root — NOT under wwwroot, so it isn't downloadable)
├── wwwroot/
│   └── assets/              (compiled/rewritten Markdown assets)
└── ...
```

but **doesn't contain the CMS compiler/tools**.

The final Azure App Service application should be effectively:

```text
ASP.NET application
+
immutable SQLite database
```

The database is generated before deployment.

---

# Phase 17 — Azure deployment

!! THIS IS ONLY INFORMATION ON HOW CI/CD SHOULD WORK. DON'T IMPLEMENT!!

Your CI/CD pipeline becomes:

```text
Git
 │
 ▼
dotnet restore
 │
 ▼
dotnet build
 │
 ├── compile Markdown
 │
 └── generate site.db
 │
 ▼
dotnet publish
 │
 ▼
Azure App Service
```

The production application only reads SQLite.

No CMS content editing occurs on the server.

---

# Phase 18 — Build a sample application

This is important. Don't develop the CMS purely against unit tests.

Create:

```text
samples/
└── GeekProject.BoringCms.Sample/
```

with:

```text
content/
├── blog/
│   └── 2026/
│       └── 08/
│           └── hello-world.md
│
└── docs/
    ├── index.md
    ├── getting-started/
    │   ├── index.md
    │   └── installation.md
    └── api/
        ├── index.md
        └── content.md
```

Then verify:

```text
/blog/hello-world

/docs
/docs/getting-started
/docs/getting-started/installation
/docs/api
/docs/api/content
```

This sample will become extremely useful for testing the NuGet package itself.

---

# Phase 19 — Test the important edge cases

I'd prioritize these tests.

### Blog

* [ ] Filename generates correct slug
* [ ] Explicit slug overrides filename
* [ ] Spaces/special characters are handled (incl. `C#` → `csharp`)
* [ ] Draft isn't publicly accessible
* [ ] Draft IS accessible when `IncludeDrafts` is enabled
* [ ] Two posts can't have the same slug
* [ ] Year/month directories set `PublishedAt` but don't affect the URL
* [ ] `UpdatedAt` comes from Git (and falls back to file mtime without Git)
* [ ] URL is composed from `options.Path` + slug at runtime
* [ ] Assets are copied to wwwroot and relative links are rewritten
* [ ] Deleted Markdown removes the database record (dev, via rebuild)
* [ ] Renamed Markdown doesn't leave an orphan
* [ ] Markdown changes regenerate HTML

### Docs

* [ ] Directory generates hierarchy
* [ ] `index.md` represents the directory
* [ ] Root `docs/index.md` maps to `/docs`
* [ ] Nested index pages work
* [ ] Explicit slug works
* [ ] Draft doesn't appear in navigation
* [ ] Draft isn't publicly accessible (visible only when `IncludeDrafts` is enabled)
* [ ] `order` controls navigation
* [ ] Missing `order` falls back to alphabetical
* [ ] Navigation URLs are composed from `options.Path` at runtime
* [ ] Duplicate paths fail compilation
* [ ] Invalid hierarchy fails compilation

### Build

* [ ] First build creates DB
* [ ] Second build doesn't regenerate DB
* [ ] Markdown modification regenerates DB
* [ ] New Markdown file regenerates DB
* [ ] `CmsRebuild=true` forces regeneration
* [ ] Clean-tree (CI) build never carries an orphan record
* [ ] DB carries a schema-version stamp; runtime rejects a mismatch
* [ ] `dotnet publish` includes DB (at content root, not wwwroot) and assets
* [ ] Published output doesn't contain compiler
* [ ] Blog-only application doesn't compile docs
* [ ] Docs-only application doesn't compile blog

---

# Phase 20 — Package it properly

Once the sample application works:

```text
GeekProject.BoringCms
GeekProject.BoringCms.Tools
```

Publish both to a local NuGet feed first.

Test:

```bash
dotnet new webapp
dotnet add package GeekProject.BoringCms
dotnet add package GeekProject.BoringCms.Tools
```

Then:

```csharp
builder.Services
    .AddBoringCms()
    .AddBlog()
    .AddDocs();
```

If that experience feels effortless, you're on the right track.

---

# Suggested implementation order

I wouldn't implement all of this in the order above. I'd actually build it in these increments:

### Milestone 1 — Blog compiler

```text
Markdown
  ↓
front matter
  ↓
slug
  ↓
HTML
  ↓
SQLite
```

No ASP.NET integration yet.

### Milestone 2 — Blog runtime

```text
SQLite (read-only)
  ↓
IBlogStore
  ↓
BlogController (RCL)
  ↓
Razor
```

At this point you have a usable mini CMS.

### Milestone 3 — Docs compiler

Add the hierarchical filesystem model and `index.md`.

### Milestone 4 — Docs runtime

Add navigation and Razor integration.

### Milestone 5 — MSBuild/NuGet

Make the entire build process automatic:

```bash
dotnet build
```

### Milestone 6 — Polish

Add:

* incremental builds
* validation
* default views
* error messages
* logging
* configuration
* documentation
* sample project

### Milestone 7 — Real-world test

Use it to build an actual site and deliberately **don't add features for a while**.

The missing features you encounter while building the real site will tell you much more about what the CMS needs than designing the entire feature set up front.

---

## The architecture I'd ultimately aim for

```text
                         ASP.NET Application
                                  │
                ┌─────────────────┴──────────────────┐
                │                                    │
         AddBoringCms()                        Razor Views
                │                              (override RCL defaults)
        ┌───────┴────────┐                   ┌───────┴──────┐
        │                │                   │              │
     AddBlog()       AddDocs()            Blog Views     Docs Views
        │                │
        ▼                ▼
    IBlogStore        IDocsStore
        │                │
        └────────┬───────┘
                 │
           SQLite (read-only)
                 ▲
                 │
        GeekProject.BoringCms.Tools
                 │
        ┌────────┴─────────┐
        │                  │
   Blog Compiler      Docs Compiler
        ▲                  ▲
        │                  │
 content/blog/        content/docs/
```

The central principle I'd keep throughout the implementation is:

> **The Tools package compiles content. The CMS package serves content. The ASP.NET application renders content.**

That separation will make the project considerably easier to reason about, test, package, and deploy.
