# Repository scripts

## Documentation checks

`Test-Documentation.ps1` checks local Markdown links and extracts selected fenced
examples into temporary files, then runs the commands listed in a JSON manifest.
It requires PowerShell 5.1 or later and the runtimes selected by your manifest.
The runner itself has no dependency on .NET projects, Python, or additional modules.

From the repository root:

```powershell
./scripts/Test-Documentation.ps1 -Manifest ./scripts/documentation-checks.json
./scripts/Test-Documentation.ps1 -Root . -LinksOnly
./scripts/Test-Documentation.ps1 -Manifest ./scripts/documentation-checks.json -ExamplesOnly -Filter 'ECS*'
```

The MBG manifest runs eight console examples and builds three window examples.
Source is extracted from the documentation on every invocation; example code is
not copied into a second maintained source file.

### Output and artifacts

- `PASS` / `FAIL` lines identify checks; the final summary includes elapsed time.
- Successful command output is hidden; use `-Verbose` to show it. Failures include
  command, exit code and captured output.
- `-Color Auto` enables ANSI colors in a supported interactive terminal. `Always`
  forces escape sequences; `Never` produces plain text. Auto honors `NO_COLOR`
  and `TERM=dumb` and disables color for redirected output.
- Exit code is **0** for success and **1** for any failure. Independent examples
  continue after a failed check.
- Each run creates a unique `doc-check-*` directory under the system temporary
  directory. Use `-ArtifactsDirectory <path>` to choose another parent.
- Successful runs remove generated files; `-KeepArtifacts` retains them. Failed
  runs retain files automatically and print the directory for inspection.
- Commands run in separate numbered example directories, in manifest order.
  `timeoutSeconds` applies to each command (default 120).

### Reuse in another project

Copy `Test-Documentation.ps1` and create your own manifest. All paths in a manifest
are relative to its `root`; `root` itself is relative to the manifest location.
An explicit `-Root` overrides it. Without a manifest, `-LinksOnly` uses the current
directory and checks `README.md` and `docs`.

This example checks Python documentation rather than C#:

```json
{
  "version": 1,
  "root": "..",
  "markdownPaths": ["README.md", "docs"],
  "timeoutSeconds": 30,
  "examples": [
    {
      "name": "Python / greeting",
      "files": [
        {
          "path": "example.py",
          "snippets": [
            { "path": "docs/quickstart.md", "heading": "Greeting", "language": "python" }
          ]
        }
      ],
      "steps": [
        { "command": "python", "arguments": ["example.py"], "outputContains": "Hello" }
      ]
    }
  ]
}
```

Only explicitly selected examples execute. A manifest is executable configuration:
use it with the same trust as a build script. Commands are executable names/paths,
not shell expressions; invoke `pwsh`, `bash`, etc. explicitly when needed.

### Manifest reference (version 1)

| Field | Default / behavior |
| --- | --- |
| `root` | `.` relative to manifest directory |
| `markdownPaths` | `README.md`, `docs`; files or recursively searched directories |
| `excludeDirectories` | `.git`, `.vs`, `bin`, `obj`, `node_modules`, `artifacts` |
| `files` | Shared generated files for every example |
| `timeoutSeconds` | 120; each example can override |
| `examples[].name` | Display name; matched by PowerShell wildcard `-Filter` |
| `examples[].files` | Additional generated files; can replace shared files |
| `examples[].steps` | Required ordered commands; a failure stops that example |

Each generated file has a `path` within the example directory. Start with `text`
or a root-relative `template` file (template takes precedence). Optional `snippets`
are appended in order, or replace a named `token` within that content. Use tokens
to insert method bodies into a test harness without changing the displayed example.

Each snippet selects a root-relative Markdown `path`, optional exact ATX `heading`,
`language` (default `csharp`), and zero-based `block` (default 0). A heading scopes
selection to its section, including subsections; the next equal/higher-level
heading ends that section. Prefer heading selectors to whole-file block numbers.

Each step specifies `command`, an array of `arguments`, optional `exitCode`
(default 0), and optional case-sensitive `outputContains` for the combined stdout
and stderr. `{root}` and `{work}` expand in commands, arguments and template/text
content. Expansion is textual: escape paths appropriately for the template format
(for example XML entities if a checkout path contains `&`). Extracted snippets are
inserted verbatim.

### Markdown scope

The checker supports ordinary inline links/images, defined reference links,
percent-encoded paths, local anchors, ATX/setext headings, duplicate heading slugs
and explicit HTML `id`/`name` anchors. Root-relative links resolve from `root`.
External URLs are skipped. Code fences and inline code are excluded from link
checks. Reparse-point directories/files are skipped during recursive traversal.

This is a lightweight Markdown scanner, not a CommonMark renderer. Complex nested
labels, multiline links, HTML link elements, renderer-specific heading extensions
and links inside HTML comments are not fully modeled. Snippet selection expects
ordinary top-level fenced blocks and ATX headings; choose unambiguous headings.

### Verify the runner

```powershell
./scripts/tests/Test-Documentation.Tests.ps1
```

These integration checks need only PowerShell. They create temporary Markdown and
manifests, check link/anchor handling, snippet selection, argument quoting, output
assertions, timeout termination, artifact cleanup, path boundaries and ANSI output.

## Line endings

`normalize-eol.ps1` normalizes supported repository text files according to its
configured extension list. Pass `-Root` to use another directory.
