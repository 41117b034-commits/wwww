using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

internal sealed class Chapter2Zhuyin
{
    internal readonly struct Candidate
    {
        public readonly string word;
        public readonly int inputLength;
        public Candidate(string word, int inputLength) { this.word = word; this.inputLength = inputLength; }
    }

    // Sorted rows are packed in independent 16 KiB blocks. Load the small
    // directory once and expand only blocks actually used in this session.
    sealed class Table
    {
        sealed class Block
        {
            public string firstKey, text;
            public int offset, length;
        }

        readonly string resource;
        readonly List<Block> blocks = new List<Block>();
        ResourceRequest loading;
        byte[] packed;
        public Table(string resource) { this.resource = resource; }

        public void Prepare()
        {
            if (packed == null && loading == null) loading = Resources.LoadAsync<TextAsset>(resource);
        }

        void LoadDirectory()
        {
            var asset = loading != null && loading.isDone ? loading.asset as TextAsset : Resources.Load<TextAsset>(resource);
            packed = asset ? asset.bytes : Array.Empty<byte>();
            loading = null;
            using (var stream = new MemoryStream(packed, false))
            using (var reader = new BinaryReader(stream))
            {
                while (stream.Position < stream.Length)
                {
                    string firstKey = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
                    int length = reader.ReadInt32();
                    blocks.Add(new Block { firstKey = firstKey, offset = (int)stream.Position, length = length });
                    stream.Seek(length, SeekOrigin.Current);
                }
            }
        }

        // Returns true for an exact key or any key with this prefix.
        public bool Find(string key, out string row)
        {
            if (packed == null) LoadDirectory();
            int low = 0, high = blocks.Count;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (string.CompareOrdinal(blocks[mid].firstKey, key) <= 0) low = mid + 1;
                else high = mid;
            }
            row = null;
            if (low > 0)
            {
                var block = blocks[low - 1];
                if (block.text == null)
                {
                    using (var stream = new MemoryStream(packed, block.offset, block.length, false))
                    using (var unzip = new GZipStream(stream, CompressionMode.Decompress))
                    using (var reader = new StreamReader(unzip, Encoding.UTF8))
                        block.text = reader.ReadToEnd();
                }
                if (FindInBlock(block.text, key, out row)) return true;
            }
            return low < blocks.Count && blocks[low].firstKey.StartsWith(key, StringComparison.Ordinal);
        }

        static bool FindInBlock(string data, string key, out string row)
        {
            row = null;
            bool hasPrefix = false;
            int low = 0, high = data.Length;
            while (low < high)
            {
                int start = low + (high - low) / 2;
                while (start > low && data[start - 1] != '\n') start--;
                int tab = data.IndexOf('\t', start);
                if (tab < 0) break;
                int length = tab - start;
                int order = string.CompareOrdinal(data, start, key, 0, Math.Min(length, key.Length));
                if (order == 0)
                {
                    if (length == key.Length)
                    {
                        int end = data.IndexOf('\n', tab);
                        if (end < 0) end = data.Length;
                        row = data.Substring(tab + 1, end - tab - 1).TrimEnd('\r');
                        return true;
                    }
                    if (length > key.Length) hasPrefix = true;
                    order = length.CompareTo(key.Length);
                }
                if (order > 0) high = start;
                else
                {
                    int end = data.IndexOf('\n', tab);
                    low = end < 0 ? data.Length : end + 1;
                }
            }
            return hasPrefix;
        }
    }

    const string Tones = "ˉˊˇˋ˙";
    readonly Table phrases = new Table("Chapter2Zhuyin");
    readonly Table continuations = new Table("Chapter2ZhuyinNext");
    readonly List<Candidate> candidates = new List<Candidate>();
    readonly HashSet<string> seen = new HashSet<string>();
    string composition = "";
    string predictedText;
    int predictedCaret;
    public IReadOnlyList<Candidate> Candidates => candidates;
    public bool Composing => composition.Length != 0;
    public string Display { get; private set; } = "";

    public void Prepare() { phrases.Prepare(); continuations.Prepare(); }

    public void Type(char symbol)
    {
        if (symbol == '一') symbol = 'ㄧ';
        if (Tones.IndexOf(symbol) >= 0)
        {
            if (!Composing) return;
            if (Tones.IndexOf(composition[composition.Length - 1]) >= 0)
                composition = composition.Substring(0, composition.Length - 1);
        }
        else if (symbol < 'ㄅ' || symbol > 'ㄩ') return;
        composition += symbol;
        Convert();
    }

    public void Backspace()
    {
        if (!Composing) return;
        composition = composition.Substring(0, composition.Length - 1);
        Convert();
    }

    public void Accept(Candidate candidate)
    {
        composition = composition.Substring(candidate.inputLength);
        Convert();
    }

    public void Clear() { composition = ""; Convert(); }

    static int Part(char symbol)
    {
        if (Tones.IndexOf(symbol) >= 0) return 3;
        if (symbol >= 'ㄧ' && symbol <= 'ㄩ') return 1;
        return symbol >= 'ㄚ' ? 2 : 0;
    }

    // An omitted tone matches all five tones. A typed tone fixes both the
    // tone and the end of that syllable, including explicit first tone.
    static bool FitsTones(string pattern, int start, int[] tones)
    {
        for (int i = 0; i < pattern.Length; i += 2)
        {
            int end = start + pattern[i] - '0';
            for (int j = start + 1; j < end; j++)
                if (tones[j] != 0) return false;
            if (tones[end] != 0 && tones[end] != pattern[i + 1] - '0') return false;
            start = end;
        }
        return true;
    }

    void Convert()
    {
        candidates.Clear();
        predictedText = null;
        Display = "";
        if (!Composing) return;
        var letters = new StringBuilder();
        var display = new StringBuilder();
        var rawEnds = new int[composition.Length + 1];
        var tones = new int[composition.Length + 1];
        int previous = -1;
        for (int i = 0; i < composition.Length; i++)
        {
            char symbol = composition[i];
            int part = Part(symbol);
            if (part == 3) tones[letters.Length] = Tones.IndexOf(symbol) + 1;
            else
            {
                if (part <= previous) display.Append(' ');
                letters.Append(symbol);
            }
            display.Append(symbol);
            rawEnds[letters.Length] = i + 1;
            previous = part;
        }
        Display = display.ToString();
        FindPhrases(letters.ToString(), rawEnds, tones);
    }

    void FindPhrases(string letters, int[] rawEnds, int[] tones)
    {
        // Compose across dictionary entries, keeping the best continuations of each position.
        int length = letters.Length;
        var endings = new List<PhrasePath>[length + 1];
        endings[length] = new List<PhrasePath> { new PhrasePath("", 0) };
        for (int start = length - 1; start >= 0; start--)
        {
            endings[start] = new List<PhrasePath>(SentenceChoices + 1);
            for (int end = start + 1; end <= length; end++)
            {
                if (!phrases.Find(letters.Substring(start, end - start), out string row)) break;
                if (row == null || (start != 0 && endings[end].Count == 0)) continue;
                int insertAt = 0;
                foreach (var entry in row.Split(' '))
                {
                    var fields = entry.Split('/');
                    if (!FitsTones(fields[1], start, tones)) continue;
                    if (start == 0) candidates.Insert(insertAt++, new Candidate(fields[0], rawEnds[end]));
                    int cost = int.Parse(fields[2], System.Globalization.CultureInfo.InvariantCulture);
                    foreach (var tail in endings[end]) AddPath(endings[start], fields[0], cost, tail);
                }
            }
        }
        if (candidates.Count == 0 || candidates[0].inputLength < composition.Length)
        {
            int index = 0;
            foreach (var path in endings[0]) candidates.Insert(index++, new Candidate(path.text, composition.Length));
        }
        seen.Clear();
        candidates.RemoveAll(candidate => !seen.Add(candidate.word));
    }

    const int SentenceChoices = 4;
    readonly struct PhrasePath
    {
        public readonly string text;
        public readonly int cost;
        public PhrasePath(string text, int cost) { this.text = text; this.cost = cost; }
    }

    static void AddPath(List<PhrasePath> paths, string word, int cost, PhrasePath tail)
    {
        cost += tail.cost;
        if (paths.Count == SentenceChoices && paths[paths.Count - 1].cost <= cost) return;
        string text = word + tail.text;
        int insert = 0;
        for (int i = 0; i < paths.Count; i++)
        {
            if (paths[i].text == text)
            {
                if (paths[i].cost <= cost) return;
                paths.RemoveAt(i);
                break;
            }
            if (paths[i].cost <= cost) insert++;
        }
        paths.Insert(insert, new PhrasePath(text, cost));
        if (paths.Count > SentenceChoices) paths.RemoveAt(SentenceChoices);
    }

    public bool Predict(string text, int caret)
    {
        if (Composing || (predictedText == text && predictedCaret == caret)) return false;
        predictedText = text;
        predictedCaret = caret;
        candidates.Clear();
        if (caret == 0 || !IsHan(text[caret - 1])) return true;
        // Prefer the most specific suffix immediately before the insertion point.
        int first = caret - 1;
        while (first > 0 && caret - first < 9 && IsHan(text[first - 1])) first--;
        string row = null;
        for (; first < caret && row == null; first++)
            continuations.Find(text.Substring(first, caret - first), out row);
        foreach (string suffix in (row ?? "的 是 嗎 呢 ？").Split(' '))
            candidates.Add(new Candidate(suffix, 0));
        return true;
    }

    static bool IsHan(char c) => (c >= '\u3400' && c <= '\u9fff') || (c >= '\uf900' && c <= '\ufaff');
}
