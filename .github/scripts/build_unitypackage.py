"""Build a .unitypackage from a folder of Unity assets and their .meta files, without Unity.

A .unitypackage is a gzipped tar with one folder per asset GUID holding:
  asset (file bytes, omitted for folders), asset.meta, pathname (project-relative path).
Output is byte-for-byte deterministic so unchanged sources don't produce a new commit.

usage: build_unitypackage.py <source dir, e.g. Assets/Main/XORWIRE> <output .unitypackage>
"""
import gzip, io, os, re, sys, tarfile

GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.M)


def add(tar, name, data):
    info = tarfile.TarInfo(name)
    info.size, info.mtime, info.mode = len(data), 0, 0o644
    tar.addfile(info, io.BytesIO(data))


def build(source, output):
    source = source.replace("\\", "/").rstrip("/")
    entries = []  # (project path, file path on disk or None for folders, meta bytes)
    skipped = []

    # The source folder itself, then everything under it. Unity skips hidden and "~" names.
    for root, dirs, files in os.walk(source):
        dirs[:] = sorted(d for d in dirs if not d.startswith(".") and not d.endswith("~"))
        names = [root] if root == source else []
        names += [os.path.join(root, d) for d in dirs]
        names += [os.path.join(root, f) for f in sorted(files)
                  if not f.endswith(".meta") and not f.startswith(".")]
        for path in names:
            meta = path + ".meta"
            if not os.path.isfile(meta):
                skipped.append(path)
                continue
            with open(meta, "rb") as f:
                meta_bytes = f.read()
            entries.append((path.replace("\\", "/"), None if os.path.isdir(path) else path, meta_bytes))

    seen = {}
    buf = io.BytesIO()
    with gzip.GzipFile(fileobj=buf, mode="wb", mtime=0) as gz, tarfile.open(fileobj=gz, mode="w", format=tarfile.GNU_FORMAT) as tar:
        for project_path, disk_path, meta_bytes in sorted(entries):
            m = GUID.search(meta_bytes.decode("utf-8", "replace"))
            if not m:
                sys.exit(f"error: no guid in {project_path}.meta")
            guid = m.group(1)
            if guid in seen:
                sys.exit(f"error: duplicate guid {guid} in {project_path} and {seen[guid]}")
            seen[guid] = project_path

            if disk_path:
                with open(disk_path, "rb") as f:
                    add(tar, f"{guid}/asset", f.read())
            add(tar, f"{guid}/asset.meta", meta_bytes)
            add(tar, f"{guid}/pathname", project_path.encode("utf-8"))

    os.makedirs(os.path.dirname(output) or ".", exist_ok=True)
    with open(output, "wb") as f:
        f.write(buf.getvalue())

    for path in skipped:
        print(f"warning: skipped (no .meta): {path}")
    print(f"built {output}: {len(entries)} assets, {len(buf.getvalue()) // 1024} KB")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    build(sys.argv[1], sys.argv[2])
