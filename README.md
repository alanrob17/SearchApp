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
```

## Configuration

Default settings live in `Search/appsettings.json`:

```json
{
  "Search": {
    "RootDirectory": "G:\\Training",
    "ExcludedFolders": [
      "_Training_CleanUp",
      "Youtube"
    ]
  }
}
```

You can also override settings via environment variables:
- `SEARCH_ROOT_DIRECTORY`
- `SEARCH_EXCLUDED_FOLDERS` (pipe-separated, e.g. `_Training_CleanUp|Youtube`)
