#!/usr/bin/env python3
"""Resumen de uso de Claude Code por proyecto, para Tokenízate-meter.

Solo lectura y sin dependencias. Recorre ~/.claude/projects/*/*.jsonl modificados en los
últimos 8 días y suma, por proyecto (cada carpeta de ~/.claude/projects, nombrada con la carpeta
final de su "cwd" más corto, que es donde se abrió Claude Code) y por modelo, los tokens de
message.usage para "hoy" y "últimos 7 días" (hora local). Deduplica por message.id / requestId,
porque Claude Code escribe varias líneas por respuesta con el mismo uso.

Con un argumento (inicio de la semana de uso, en segundos Unix) agrega "models_since": tokens por modelo
desde ese momento, incluidos los subagentes (<proyecto>/<sesión>/subagents/*.jsonl).

Imprime un JSON compacto. Nunca imprime texto de las conversaciones.
Uso: python3 tokenizate-summary.py [inicio]   (o por SSH: ssh host python3 - [inicio] < tokenizate-summary.py)
"""
import glob
import json
import os
import sys
import time
from datetime import datetime, timedelta

FIELDS = ("input_tokens", "output_tokens", "cache_creation_input_tokens", "cache_read_input_tokens")
SHORT = ("in", "out", "cc", "cr")


def empty():
    return {k: 0 for k in SHORT}


def add(acc, usage):
    for f, s in zip(FIELDS, SHORT):
        v = usage.get(f)
        if isinstance(v, (int, float)):
            acc[s] += int(v)


def main():
    root = os.path.join(os.environ.get("CLAUDE_CONFIG_DIR") or os.path.expanduser("~/.claude"), "projects")
    now = datetime.now().astimezone()
    today = now.date()
    week_start = today - timedelta(days=6)
    cutoff = time.time() - 8 * 86400
    since = float(sys.argv[1]) if len(sys.argv) > 1 else None

    projects = {}
    models = {}
    models_since = {}
    seen = set()

    paths = [(p, False) for p in glob.glob(os.path.join(root, "*", "*.jsonl"))]
    if since is not None:
        # Los subagentes solo cuentan en models_since; van al final para no alterar las cifras por proyecto.
        paths += [(p, True) for p in glob.glob(os.path.join(root, "*", "*", "**", "*.jsonl"), recursive=True)]

    for path, subagent in paths:
        try:
            if os.path.getmtime(path) < cutoff:
                continue
            fh = open(path, encoding="utf-8", errors="replace")
        except OSError:
            continue
        with fh:
            for line in fh:
                if '"usage"' not in line:
                    continue
                try:
                    o = json.loads(line)
                except ValueError:
                    continue
                m = o.get("message")
                if not isinstance(m, dict) or not isinstance(m.get("usage"), dict):
                    continue
                key = m.get("id") or o.get("requestId")
                if key:
                    if key in seen:
                        continue
                    seen.add(key)
                ts = o.get("timestamp")
                try:
                    when = datetime.fromisoformat(ts.replace("Z", "+00:00")).astimezone()
                except (AttributeError, ValueError):
                    continue
                if since is not None and when.timestamp() >= since:
                    add(models_since.setdefault(m.get("model") or "?", empty()), m["usage"])
                d = when.date()
                if subagent or d < week_start:
                    continue
                folder = os.path.basename(os.path.dirname(path))
                p = projects.setdefault(folder, {"name": folder, "path": "", "today": empty(), "week": empty()})
                cwd = o.get("cwd")
                if isinstance(cwd, str) and cwd and (not p["path"] or len(cwd) < len(p["path"])):
                    p["path"] = cwd
                    p["name"] = os.path.basename(cwd.rstrip("/\\")) or cwd
                mo = models.setdefault(m.get("model") or "desconocido", {"today": empty(), "week": empty()})
                add(p["week"], m["usage"])
                add(mo["week"], m["usage"])
                if d == today:
                    add(p["today"], m["usage"])
                    add(mo["today"], m["usage"])

    out = {
        "generated": now.isoformat(timespec="seconds"),
        "projects": sorted(projects.values(), key=lambda x: -sum(x["week"].values())),
        "models": models,
    }
    if since is not None:
        out["models_since"] = models_since
    json.dump(out, sys.stdout, separators=(",", ":"))


if __name__ == "__main__":
    main()
