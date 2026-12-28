#!/usr/bin/env python3
"""Build data/<lang>.txt.gz from the FrequencyWords lists (CC-BY-SA 4.0).

Usage: python3 -I tools/build_words.py <dir with ar.txt fr.txt en.txt> data
Words are written most frequent first: the line number is the frequency rank.
"""
import gzip
import pathlib
import re
import sys

LANGS = {
    "ar": (re.compile(r"[\u0621-\u063A\u0641-\u0652]+"), 250_000, 5),
    "fr": (re.compile(r"[a-zàâæçéèêëîïôœùûüÿ]+(?:['-][a-zàâæçéèêëîïôœùûüÿ]+)*'?"), 130_000, 5),
    "en": (re.compile(r"[a-z]+(?:['-][a-z]+)*"), 100_000, 5),
}


def main(source: pathlib.Path, target: pathlib.Path) -> None:
    for lang, (pattern, limit, min_count) in LANGS.items():
        words, seen = [], set()
        with open(source / f"{lang}.txt", encoding="utf-8") as handle:
            for line in handle:
                word, _, count = line.strip().rpartition(" ")
                if not word or int(count) < min_count:
                    continue
                if word in seen or not pattern.fullmatch(word):
                    continue
                seen.add(word)
                words.append(word)
                if len(words) == limit:
                    break
        # mtime=0 keeps the output byte-identical between runs.
        payload = gzip.compress(("\n".join(words) + "\n").encode(), 9, mtime=0)
        (target / f"{lang}.txt.gz").write_bytes(payload)
        print(lang, len(words), len(payload))


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]))
