#!/usr/bin/env python3
"""Build data/<lang>.txt.gz from the FrequencyWords lists (CC-BY-SA 4.0).

Usage: python3 -I tools/build_words.py <dir with ar.txt fr.txt en.txt> data
Words are written most frequent first: the line number is the frequency rank.
"""
import gzip
import pathlib
import re
import sys

ARABIC_SCRIPT = "\u0621-\u063A\u0641-\u0652"

LANGS = {
    "ar": (re.compile(f"[{ARABIC_SCRIPT}]+"), 200_000, 5),
    "fa": (re.compile(f"[{ARABIC_SCRIPT}\u067E\u0686\u0698\u06A9\u06AF\u06CC\u200C]+"), 100_000, 5),
    "fr": (re.compile(r"[a-zàâæçéèêëîïôœùûüÿ]+(?:['-][a-zàâæçéèêëîïôœùûüÿ]+)*'?"), 120_000, 5),
    "en": (re.compile(r"[a-z]+(?:['-][a-z]+)*"), 100_000, 5),
    "es": (re.compile(r"[a-záéíóúüñ]+"), 120_000, 5),
    "de": (re.compile(r"[a-zäöüß]+"), 130_000, 5),
    "tr": (re.compile(r"[a-zçğıöşüâîû]+"), 180_000, 5),
    "ru": (re.compile(r"[а-я]+(?:-[а-я]+)*"), 180_000, 5),
}

# The same folding as LanguageModel.Fold, so that lookups match.
FOLD = {"fa": str.maketrans("\u064A\u0643", "\u06CC\u06A9"), "ru": str.maketrans("ё", "е")}


def main(source: pathlib.Path, target: pathlib.Path) -> None:
    for lang, (pattern, limit, min_count) in LANGS.items():
        words, seen = [], set()
        with open(source / f"{lang}.txt", encoding="utf-8") as handle:
            for line in handle:
                word, _, count = line.strip().rpartition(" ")
                word = word.translate(FOLD.get(lang, {}))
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
