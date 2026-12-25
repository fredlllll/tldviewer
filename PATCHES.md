# Vendored AssetRipper

| | |
|---|---|
| Upstream | https://github.com/AssetRipper/AssetRipper |
| Fork | https://github.com/fredlllll/AssetRipper |
| Branch | `tld` |
| Base | tag `2.0.0` = `1ac666f47d8e9dedf96afb0b914c70d7656151ea` |
| Path | `vendor/AssetRipper` (git submodule) |

The submodule is pinned to the `tld` branch of the fork, which carries the
TLD-specific changes as ordinary commits on top of upstream 2.0.0. A fresh clone
only needs the submodule:

```powershell
git submodule update --init --recursive
```

No patch file or apply step is involved; the submodule working tree stays
clean.

## Changes relative to 2.0.0

The fork has a single commit on top of the upstream tag, `Add TLD exporter
changes`. It is the squashed result of the changes previously kept in
`vendor/AssetRipper.patch`:

- Skip lower LODs, shadow meshes, impostor meshes and collision helpers in
  scene exports.
- Deduplication improvements for overlapping meshes and duplicate placements.
- Fix terrain axes in `GlbTerrainBuilder`.
- Avoid vertex colors on rock cliff 09.
- Expose scene draw meshes for viewer packages via `GlbLevelBuilder.BuildDrawMeshes`
  and `GlbDrawMesh`.
- Honour the caller's `includeAllLods` flag when collecting draw meshes instead
  of the static `GlbLevelBuilder.IncludeAllLods` property.

The last two are what the exporter calls. `ShouldSkipForVisualization` read the
static `IncludeAllLods` property, which the exporter no longer sets, so package
exports dropped every `_LOD1+` object before the LOD logic saw it. The draw-mesh
entry point now takes `includeAllLods` as a parameter, and
`GlbLevelBuilder.cs` exposes the per-scene draw meshes the viewer packages are
built from.

## Updating

1. Fetch the new upstream tag in the submodule and rebase the `tld` branch onto
   it, resolving conflicts:

   ```powershell
   git -C vendor/AssetRipper fetch upstream --tags
   git -C vendor/AssetRipper rebase <new-upstream-tag>
   ```

2. Push the rebased branch to the fork.
3. Update the pin (`git add vendor/AssetRipper`) and the table above
   (including the new base tag).

If the fork's `origin` doesn't exist locally, add it with
`git -C vendor/AssetRipper remote add origin https://github.com/fredlllll/AssetRipper.git`;
the upstream repository is kept as `upstream`.

## If `vendor/AssetRipper` is empty

`dotnet build` stops with one error:

```
vendor/AssetRipper is not checked out, so its projects cannot be built.
Run 'git submodule update --init --recursive' in the repository root, then build again.
```

Run that command and build again. Without the check the missing project
reference merely produces a warning and then dozens of `CS0246` errors for every
AssetRipper type, which is hard to read and easy to mistake for a code problem.
