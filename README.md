# Search Application

This is a simple CLI application to search two-level training directories (`<Root>\<Company>\<Project>`) and list matching projects sorted from latest to oldest.

## Usage

```bash
Search "ASP.Net Core|Docker|Kubernetes"
```

This searches for project directories matching any of the phrases separated by `|` (case-insensitive).

### Options

- `<terms>`: One or more search phrases separated by `|` (use double quotes for phrases containing spaces).
- `-d`, `--after <date>`: Return projects created after `<date>`. Accepted formats: `yyyy-MM-dd`, `dd-MM-yyyy`, `d/M/yyyy`, `yyyy/M/d`.
- `-r`, `--root <path>`: Override the root directory configured in `appsettings.json`.
- `--refresh`: Force a full rescan and rebuild the local incremental index cache.
- `--no-cache`: Bypass the local incremental index cache and stream directly from disk.
- `-h`, `--help`: Show usage instructions.

### Examples

```bash
# Multi-term search
Search "ASP.Net Core|Docker|Kubernetes"

# Projects created after a date
Search -d 2026-01-01

# Combine search terms with a date filter
Search "ASP.Net Core|Docker" -d 01-01-2026

# Override the root training folder
Search "Docker" -r D:\Training

# Force rebuilding the local cache
Search "Docker" --refresh
```

## Configuration & Caching

Default settings live in `Search/appsettings.json`:

```json
{
  "Search": {
    "RootDirectory": "G:\\Training",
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
