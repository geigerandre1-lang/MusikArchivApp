#!/usr/bin/env python3
"""Mirrors SheetMusicPaths.SanitizeFileNamePart / GenerateFileName for a quick check."""

from __future__ import annotations


def transliterate_german(value: str) -> str:
    mapping = {
        "ä": "ae",
        "ö": "oe",
        "ü": "ue",
        "Ä": "Ae",
        "Ö": "Oe",
        "Ü": "Ue",
        "ß": "ss",
    }
    return "".join(mapping.get(ch, ch) for ch in value)


SPECIAL = set('/\\?%*:|"<>#&{}[]=;!@$\'`,._')


def sanitize_file_name_part(value: str | None, fallback: str = "Ohne-Angabe") -> str:
    if value is None or not value.strip():
        return fallback

    source = transliterate_german(value.strip())
    out: list[str] = []
    last_was_dash = False
    for ch in source:
        if ch.isalnum():
            out.append(ch)
            last_was_dash = False
            continue
        if ch == "+":
            if out and not last_was_dash:
                out.append("+")
                last_was_dash = False
            continue
        if ch == "-" or ch.isspace() or ch in SPECIAL:
            if not out or last_was_dash:
                continue
            out.append("-")
            last_was_dash = True

    sanitized = "".join(out).strip("-+")
    if not sanitized:
        return fallback
    if len(sanitized) > 80:
        sanitized = sanitized[:80].rstrip("-+")
    if sanitized[0].isalpha() and sanitized[0].islower():
        sanitized = sanitized[0].upper() + sanitized[1:]
    return sanitized


def generate_file_name(title: str, arranger: str | None, instrument: str, extension: str) -> str:
    name = sanitize_file_name_part(title, "Ohne-Titel")
    arr = sanitize_file_name_part(arranger, "Ohne-Arrangeur")
    inst = sanitize_file_name_part(instrument, "Ohne-Instrument")
    if extension and not extension.startswith("."):
        extension = "." + extension
    return f"{name}_{arr}_{inst}{extension}"


def main() -> None:
    cases = [
        (
            "auf der?höhe/solo",
            "Wolfgang Treml",
            "Flöte 1",
            ".pdf",
            "Auf-der-hoehe-solo_Wolfgang-Treml_Floete-1.pdf",
        ),
        (
            "März-Fest",
            "J. Müller",
            "Flöte 1+Flöte 2",
            ".pdf",
            "Maerz-Fest_J-Mueller_Floete-1+Floete-2.pdf",
        ),
        (
            "Test?",
            None,
            "Gesamt",
            ".pdf",
            "Test_Ohne-Arrangeur_Gesamt.pdf",
        ),
    ]

    failed = 0
    for title, arranger, instrument, ext, expected in cases:
        actual = generate_file_name(title, arranger, instrument, ext)
        ok = actual == expected
        print(("OK " if ok else "FAIL"), actual)
        if not ok:
            print("  expected:", expected)
            failed += 1

    if failed:
        raise SystemExit(failed)


if __name__ == "__main__":
    main()
