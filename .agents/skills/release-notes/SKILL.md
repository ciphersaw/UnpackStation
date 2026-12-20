---
name: release-notes
description: Create or update bilingual (English first, Simplified Chinese second) release notes at docs/release-notes/<tag>.md for GitHub Releases. Use when the user asks to write release notes, draft a GitHub Release description, or generate versioned changelog notes (发布说明、更新日志、GitHub Release 文案).
---

# Release Notes Skill

Write release notes that can be pasted directly into a GitHub Release description.
Follow mainstream open-source conventions: a short highlights section followed by
grouped change entries, with **English first and Simplified Chinese second**.

`docs/release-notes/v1.0.0.md` is the canonical style reference for this repository.

## Scope

- Release notes only describe **what the release delivers** and **what changed**.
- Downloads, checksums and verification, system requirements, notes or known issues,
  and license information belong in README and the release assets; never add them to a
  release note.
- Describe the **final state** of the shipped version, not the development process.
  Write "the interface uses the WPF-UI Fluent framework", not "migrated the interface
  to WPF-UI Fluent"; write "the settings window provides ...", not "replaced the
  settings flyout with a window". Fold internal refactors, migrations, renames,
  cleanups and pre-release fixes into the feature description instead of listing them
  as separate entries.
- Do not append a full changelog or compare link.

## Output

- One file per release tag: `docs/release-notes/<tag>.md`, for example
  `docs/release-notes/v1.0.0.md`.
- Use GitHub Flavored Markdown only; no YAML front matter and no HTML wrapper.
- The entire file is the GitHub Release body, so it must stand on its own and remain
  readable outside the repository.
- Only edit the release file for the requested version; do not rewrite existing notes
  for other versions.

## Workflow

### 1. Collect Facts

Read everything from the repository; never invent facts, links, numbers or claims.

- **Tag and date:** use the tag and date requested by the user; otherwise use the version
  in the project manifest and today's date (`YYYY-MM-DD`).
- **Previous release:** `git tag --sort=-creatordate` to find the prior tag for the
  release range, and check `docs/release-notes/` for an existing note whose style
  should be kept.
- **Changes:** `git log <prev>..HEAD` and `git diff --stat <prev>..HEAD`; for a first
  release, review the full history with `git log --reverse` and read the full commit
  messages, not only the subjects.
- **Product context:** read `README.md`, `README.zh-CN.md`, manifests and only the
  source or tests needed to confirm user-facing behavior.
- **Checks:** mention build or test results only when they were actually run.

### 2. Distill Changes

- Merge related commits into one outcome-focused bullet; never dump commit subjects.
- Write each bullet as the final behavior or capability that ships in the release, not
  as the work done to get there. Commits that refactor, migrate, rename, clean up or
  fix features introduced in the same version are not separate change entries; merge
  their resulting behavior into the relevant feature bullet.
- Skip internal-only work (docs, CI, test-only changes, refactors, renames, cleanup)
  unless it changes what users receive; never invent entries to fill a category.
- Put breaking changes first with clear migration steps.
- **Initial release:** describe the complete final feature set with `Highlights` and
  `Added` only; omit `Changed`, `Improved`, `Fixed` and `Removed` entries that only
  reflect pre-release iteration. Organize `Added` under bold feature-group labels when
  the list is long.
- **Later releases:** use only the non-empty categories that represent real differences
  from the previous released version.
- Select 3-5 items for Highlights; omit Highlights for small patch releases.
- Thank contributors only when contributor data is available.

### 3. Categories

Use only non-empty categories, in this order:

| Category         | 简体中文   | When to use                                       |
| ---------------- | ---------- | ------------------------------------------------- |
| Highlights       | 更新亮点   | Most important changes in this release            |
| Added            | 新增       | New user-facing capabilities                      |
| Breaking Changes | 破坏性变更 | Incompatible changes; migration steps required    |
| Changed          | 修改       | Behavior, workflow or UI structure changes        |
| Improved         | 优化       | Performance, reliability or usability refinements |
| Fixed            | 修复       | Bug fixes                                         |
| Removed          | 删除       | Removed features, options or support              |
| Deprecated       | 弃用       | Features scheduled for removal                    |
| Security         | 安全       | Hardening or vulnerability fixes                  |

An initial release normally uses only `Highlights` and `Added`; the remaining categories
are for later releases. Do **not** add `Downloads`, `Verification`, `Requirements`,
`Notes`, `Known Issues` or `License` sections — keep that content in README and the
release assets.

### 4. Bilingual Layout (English First, Chinese Second)

The document has one title, then an English section, then a horizontal rule, then a
Chinese section:

```markdown
# <Project> <tag>

**Release date:** YYYY-MM-DD · **Tag:** `<tag>`

[English](#english) | [简体中文](#简体中文)

## English

...

---

## 简体中文

...
```

- The English section always comes first; the Chinese section always comes second.
- Both sections mirror each other exactly in heading structure, group labels, order,
  counts, links, code identifiers and names.
- GitHub generates the anchors `#english` and `#简体中文` from the two section headings;
  keep those exact headings so the language switch keeps working.
- Write the Chinese section naturally for Chinese readers instead of translating word
  for word. Keep product names, commands, flags, paths, file formats and technical
  identifiers unchanged; translate UI labels and add the original term in parentheses
  when it helps recognition.

### 5. Template

Use this layout, modelled on `docs/release-notes/v1.0.0.md`, and delete any section
without real content. Related bullets inside a change category can be grouped under
short bold labels so the note stays scannable.

````markdown
# Project vX.Y.Z

**Release date:** YYYY-MM-DD · **Tag:** `vX.Y.Z`

[English](#english) | [简体中文](#简体中文)

## English

**Initial release.** One or two sentences describing what the release is.

### Highlights

- **Short lead-in.** One or two sentences on the highest-impact capability.

### Added

**Feature group**
- User-facing capability, written as a complete sentence ending with a period.
- Another capability in the same area.

**Another feature group**
- ...

---

## 简体中文

**首次发布。** 用一两句话说明本次发布的内容。

### 更新亮点

- **简短概括。** 用一两句话说明影响最大的能力。

### 新增

**功能分组**
- 面向用户的能力，使用完整句子并以句号结尾。
- 同一功能区域的其他能力。

**另一个功能分组**
- ...
````

For later releases, add only the relevant change categories in the same style, for
example `### Changed` / `### 修改`, `### Improved` / `### 优化`, `### Fixed` /
`### 修复`, `### Removed` / `### 删除`, `### Security` / `### 安全`, and group their
bullets with bold labels when useful.

### 6. Style Rules

- Highlights: 3-5 bullets. Start each with a short bold lead-in sentence followed by
  the detail, for example `- **Extract packages without running installers.** ...`;
  Chinese uses the same pattern, e.g. `- **无需运行安装程序即可解包。** ...`.
- Under `Added` and other change categories, write complete sentences ending with a
  period (`。` in Chinese); start with the user-visible outcome where natural.
- Group related bullets under short bold labels (`**Feature group**` /
  `**功能分组**`) when a category has multiple areas; keep the same groups and order in
  both languages.
- One bullet = one change, kept short; no marketing adjectives and no internal jargon.
- Describe shipped behavior, not development history: avoid wording such as
  `migrated`, `replaced`, `renamed`, `refactored`, `cleaned up`, or fixes to features
  first introduced in this same version.
- Use inline code for paths, commands, flags, config keys and formats.
- Use `YYYY-MM-DD` dates and exact tag strings, preserving any leading `v`.
- Do not use emoji unless the user explicitly asks for them.
- Never leave placeholders such as `TBD`, `TODO` or `<version>` in the finished file.
- Keep the note focused on changes: no download tables, checksum blocks, verification
  commands, system requirements, general notes, license notices or changelog links.
- Do not use relative repository paths in a GitHub Release body — use full URLs for
  links.
- First release: start the summary with `**Initial release.**` / `**首次发布。**` and
  omit comparisons with a prior tag.
- Do not append a full changelog or compare link.

### 7. Final Check

Before finishing, verify:

- Every claim comes from commits, code, docs or manifests.
- Every entry states the final shipped behavior; no development-process narration
  (migrations, refactors, renames, cleanups, or fixes to same-version features).
- Entries use the right categories with bold feature-group labels where helpful.
- English and Chinese sections match section by section, group by group and fact by
  fact.
- No placeholders, no broken anchors or links, no static README content.
- Version numbers and names are copied exactly.
- The file is saved at `docs/release-notes/<tag>.md` and is ready to paste into the
  GitHub Release description.
