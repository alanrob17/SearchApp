# Search Application

![.NET 9.0](https://img.shields.io/static/v1?label=.NET&message=9.0&color=512BD4&logo=dotnet&logoColor=white&style=flat)
![C# 13](https://img.shields.io/static/v1?label=C%23&message=13&color=239120&style=flat)
![xUnit](https://img.shields.io/static/v1?label=xUnit&message=2.9.3&color=512BD4&style=flat)
![Platform](https://img.shields.io/static/v1?label=Platform&message=Windows&color=0078D6&style=flat)

This is a simple CLI application to search two-level training directories (`<Root>\<Company>\<Project>`) and list matching projects sorted from latest to oldest.

## Usage

```bash
Search "Agentic|AI"
```

By default, multi-term searches match project directories containing **all** phrases separated by `|` in the same project name (case-insensitive). Pass `--any` (or `--or`) to match project directories containing **any** of the phrases across multiple projects.

### Options

- `<terms>`: One or more search phrases separated by `|` (use double quotes for phrases containing spaces).
- `--all`, `--and`: Match project names containing **all** search terms (default).
- `--any`, `--or`: Match project names containing **any** of the search terms.
- `-d`, `--after <date>`: Filter by year (`yyyy`: projects created from `<yyyy>-01-01` onwards, e.g. `2020`) or full date (`yyyy-MM-dd`, `dd-MM-yyyy`, `d/M/yyyy`, `yyyy/M/d`: projects created after `<date>`).
- `-r`, `--root <path>`: Override the root directory configured in `appsettings.json`.
- `--refresh`: Force a full rescan and rebuild the local incremental index cache.
- `--no-cache`: Bypass the local incremental index cache and stream directly from disk.
- `-h`, `--help`: Show usage instructions.

### Examples

```bash
# Match projects containing ALL terms (default)
Search "Agentic|AI"

# Match projects containing ANY of the terms
Search "Agentic|AI" --any

# Explicit --all / --and
Search "ASP.Net Core|Docker" --all

# Projects created from 2020-01-01 onwards
Search -d 2020

# Combine search terms with a year filter (2020-01-01 onwards)
Search "Agentic|AI" -d 2020

# Projects created after a specific date
Search -d 2026-01-01

# Combine search terms with a date filter
Search "ASP.Net Core|Docker" --any -d 01-01-2026

# Override the root training folder
Search "Docker" -r Y:\Training

# Force rebuilding the local cache
Search "Docker" --refresh
```

## Configuration & Caching

Default settings live in `Search/appsettings.json`:

```json
{
  "Search": {
    "RootDirectory": "Z:\\Training",
    "ExcludedFolders": [
      "_Training_CleanUp",
      "Youtube"
    ],
    "CacheEnabled": true,
    "CacheDirectory": null
  }
}
```

When `CacheEnabled` is `true`, Search maintains a lightweight per-root index under `%LocalAppData%\SearchApp\` (or `CacheDirectory` if set). On subsequent searches, it checks each top-level company folder's `LastWriteTimeUtc` and only rescans company folders that changed, avoiding redundant project-level filesystem scans.

You can also override settings via environment variables:
- `SEARCH_ROOT_DIRECTORY`
- `SEARCH_EXCLUDED_FOLDERS` (pipe-separated, e.g. `_Training_CleanUp|Youtube`)
- `SEARCH_CACHE_ENABLED` (`true`/`false` or `1`/`0`)
- `SEARCH_CACHE_DIRECTORY`
