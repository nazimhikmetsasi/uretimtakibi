# Project instructions

## Git workflow

- The project owner performs all commits and pushes. Do not run git commit or git push.
- When an implementation section is complete, give the owner PowerShell commands with `cd`, an explicit `git add` list, and `git commit`. Give remote setup separately when relevant.

## Graphify

- For `/graphify`, load the installed Graphify skill first.
- If `graphify-out/graph.json` exists, use the graph before the first grep, search, or source-file read for a codebase question. Include this rule in prompts for subagents that explore code.
- Use Graphify's structural commands for precise lookups and `query`, `path`, or `explain` for broader questions. Read the graph report for architecture reviews when more context is needed.
- After modifying code, run `graphify update .` to refresh the graph with AST extraction.

## Progress tracking

- Keep docs/GELISTIRME-DURUMU.md current at meaningful checkpoints. Record verified results, work in progress, and the next step.
