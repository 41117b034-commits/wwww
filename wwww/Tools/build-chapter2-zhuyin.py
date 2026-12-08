"""Build the offline Chapter 2 input tables from McBopomofo data/data.txt."""

import argparse
import gzip
import struct
from collections import defaultdict
from pathlib import Path

from reportlab.pdfbase.ttfonts import TTFontFile


ROOT = Path(__file__).resolve().parents[1]
TONES = "ˉˊˇˋ˙"
# Common continuations in a conversation. Entries are the text to append.
# Dictionary-derived completions follow these when more choices are available.
DIALOGUE = """
你 好 們 是 知道 覺得 可以 叫
你好 嗎 ，請問 ，我想問 ！
妳好 嗎 ，請問 ！
您好 ，請問 嗎 ！
請 問 告訴我 說
請問 這裡 為什麼 你們 可以 誰
我 想 知道 可以 們 是
我想 知道 問 了解 聽聽
想知道 為什麼 這裡 你們 怎麼
想問 一下 你 為什麼 這裡
謝謝 你 您 你們 ！
謝謝你 們 的幫忙 ！
你們 為什麼 怎麼 會 在 的
我們 可以 要 一起 的
這 裡 是 個 樣
這裡 是 有 的 為什麼
這是 什麼 哪裡 誰
那裡 有 是 在哪裡
知道 嗎 為什麼 怎麼
為什麼 要 會 不能 這樣
什麼 時候 地方 意思 原因 名字
你叫 什麼名字
怎麼 了 辦 走 知道
可以 嗎 告訴我 幫忙
能不能 告訴我 幫忙 一起
誰 是 在 知道
在哪 裡 邊
在哪裡 ？ 呢
什麼時候 開始 出發 回來
告訴我 嗎 為什麼 這裡
發生 了 什麼 什麼事
發生了 什麼事 什麼
這棵 樹 巨木
森林 裡 的 為什麼
森林裡 有 的
巨木 是 在 為什麼
砍樹 為什麼 的時候
為什麼要 砍樹 搬木頭
聖地 在哪裡 的 是
族人 們 的 為什麼
警察 為什麼 的 要求
木頭 要 怎麼 是
工資 是 多少 為什麼
部落 的 裡 在哪裡
祖靈 是 的 會
規定 是 為什麼 什麼
以前 的 這裡 是
現在 怎麼辦 是 要
"""


def write_rows(path, rows):
    def write_block(output, block):
        first_key = block[:block.index(b"\t")]
        compressed = gzip.compress(block, compresslevel=9, mtime=0)
        output.write(struct.pack("<H", len(first_key)) + first_key)
        output.write(struct.pack("<I", len(compressed)) + compressed)

    with path.open("wb") as output:
        block = bytearray()
        for key in sorted(rows):
            row = (key + "\t" + " ".join(rows[key]) + "\n").encode("utf-8")
            if block and len(block) + len(row) > 16384:
                write_block(output, block)
                block.clear()
            block.extend(row)
        if block:
            write_block(output, block)


def build(source, output):
    glyphs = TTFontFile(str(ROOT / "Assets/中文字體/STKAITI.TTF")).charToGlyph
    readings = defaultdict(dict)
    word_scores = {}
    usual_reading = {}
    for line in source.read_text(encoding="utf-8-sig").splitlines():
        if not line or not "ㄅ" <= line[0] <= "ㄩ":
            continue
        reading, word, score = line.split()
        if not all(("\u3400" <= c <= "\u9fff" or "\uf900" <= c <= "\ufaff")
                   and glyphs.get(ord(c)) for c in word):
            continue
        letters, pattern = [], []
        for syllable in reading.split("-"):
            bare = syllable.rstrip(TONES)
            tone = TONES.index(syllable[-1]) + 1 if syllable[-1] in TONES else 1
            letters.append(bare)
            pattern.append(f"{len(bare)}{tone}")
        # Each pair in the pattern records the number of symbols and the tone.
        key, entry = "".join(letters), (word, "".join(pattern))
        weight = float(score)
        readings[key][entry] = max(weight, readings[key].get(entry, -float("inf")))
        if weight > word_scores.get(word, -float("inf")):
            word_scores[word] = weight
            usual_reading[word] = (key, entry[1])

    next_words = defaultdict(list)
    for line in DIALOGUE.strip().splitlines():
        prefix, *choices = line.split()
        next_words[prefix].extend(choices)
        # Give the same common word pairs a modest preference during phonetic
        # conversion, e.g. the last word of 我想問 over an unrelated homophone.
        for suffix in choices:
            if prefix not in usual_reading or suffix not in usual_reading:
                continue
            left, left_pattern = usual_reading[prefix]
            right, right_pattern = usual_reading[suffix]
            phrase, key, pattern = prefix + suffix, left + right, left_pattern + right_pattern
            weight = word_scores[prefix] + word_scores[suffix] + 1.2
            entry = (phrase, pattern)
            readings[key][entry] = max(weight, readings[key].get(entry, -float("inf")))
            if weight > word_scores.get(phrase, -float("inf")):
                word_scores[phrase] = weight
                usual_reading[phrase] = (key, pattern)

    rows = {}
    for key, entries in readings.items():
        ranked = sorted(entries.items(), key=lambda item: (-item[1], item[0]))
        rows[key] = [f"{word}/{pattern}/{round(-100 * score)}"
                     for (word, pattern), score in ranked]
    write_rows(output / "Chapter2Zhuyin.bytes", rows)

    for word in sorted(word_scores, key=lambda w: (-word_scores[w], w)):
        for end in range(1, len(word)):
            choices = next_words[word[:end]]
            suffix = word[end:]
            if len(choices) < 10 and suffix not in choices:
                choices.append(suffix)
    write_rows(output / "Chapter2ZhuyinNext.bytes", next_words)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="McBopomofo data/data.txt")
    parser.add_argument("--output", type=Path, default=ROOT / "Assets/Resources")
    args = parser.parse_args()
    build(args.source, args.output)
