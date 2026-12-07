using System;
using System.Collections.Generic;
using UnityEngine;

// Readings in the bundled table are ordinally sorted; words on a line are
// already in frequency order. Only the rows the player types are decoded.
internal sealed class Chapter2Zhuyin
{
    internal readonly struct Candidate
    {
        public readonly string word;
        public readonly int syllables;
        public Candidate(string word, int syllables) { this.word = word; this.syllables = syllables; }
    }

    const string Tones = "ˉˊˇˋ˙";
    const int LongestDictionaryPhrase = 9;
    readonly List<string> readings = new List<string>();
    readonly List<Candidate> candidates = new List<Candidate>();
    readonly HashSet<string> seen = new HashSet<string>();
    ResourceRequest loading;
    string table;
    public IReadOnlyList<Candidate> Candidates => candidates;
    public bool Composing => readings.Count != 0;
    public string Display { get; private set; } = "";

    public void Prepare()
    {
        if (table == null && loading == null) loading = Resources.LoadAsync<TextAsset>("Chapter2Zhuyin");
    }

    static int Part(char symbol)
    {
        if (Tones.IndexOf(symbol) >= 0) return 3;
        if (symbol >= 'ㄧ' && symbol <= 'ㄩ') return 1;
        return symbol >= 'ㄚ' ? 2 : 0;
    }

    public void Type(char symbol)
    {
        int slot = Part(symbol);
        int last = readings.Count - 1;
        if (last < 0)
        {
            if (slot == 3) return;
            readings.Add(symbol.ToString());
        }
        else
        {
            string current = readings[last];
            int previous = Part(current[current.Length - 1]);
            if (slot == 3 && previous == 3)
                readings[last] = current.Substring(0, current.Length - 1) + symbol;
            else if (slot <= previous) readings.Add(symbol.ToString());
            else readings[last] = current + symbol;
        }
        Refresh();
    }

    public void Backspace()
    {
        int last = readings.Count - 1;
        if (last < 0) return;
        string syllable = readings[last];
        if (syllable.Length == 1) readings.RemoveAt(last);
        else readings[last] = syllable.Substring(0, syllable.Length - 1);
        Refresh();
    }

    public void Accept(Candidate candidate)
    {
        readings.RemoveRange(0, candidate.syllables);
        Refresh();
    }

    public void Clear()
    {
        readings.Clear();
        Refresh();
    }

    void Refresh()
    {
        candidates.Clear();
        seen.Clear();
        Display = string.Join(" ", readings);
        if (!Composing) return;
        if (table == null)
        {
            var asset = loading != null && loading.isDone ? loading.asset as TextAsset : Resources.Load<TextAsset>("Chapter2Zhuyin");
            table = asset ? asset.text : "";
            loading = null;
        }
        // Longest exact phrase first. Shorter prefixes are also selectable,
        // so an uncommon name can always be committed one character at a time.
        int count = Math.Min(readings.Count, LongestDictionaryPhrase);
        string key = string.Join("-", count == readings.Count ? readings : readings.GetRange(0, count)).Replace("ˉ", "");
        while (count > 0)
        {
            AddRow(key, count);
            string last = readings[count - 1];
            if (count == readings.Count && Part(last[last.Length - 1]) != 3)
                for (int i = 1; i < Tones.Length; i++) AddRow(key + Tones[i], count);
            if (--count > 0) key = key.Substring(0, key.LastIndexOf('-'));
        }
    }

    void AddRow(string key, int syllables)
    {
        int low = 0, high = table.Length;
        while (low < high)
        {
            int start = low + (high - low) / 2;
            while (start > low && table[start - 1] != '\n') start--;
            int tab = table.IndexOf('\t', start);
            if (tab < 0) return;
            int length = tab - start;
            int order = string.CompareOrdinal(table, start, key, 0, Math.Min(length, key.Length));
            if (order == 0) order = length.CompareTo(key.Length);
            if (order > 0) { high = start; continue; }
            int end = table.IndexOf('\n', tab);
            if (end < 0) end = table.Length;
            if (order < 0) { low = end + 1; continue; }
            foreach (string word in table.Substring(tab + 1, end - tab - 1).TrimEnd('\r').Split(' '))
                if (seen.Add(word)) candidates.Add(new Candidate(word, syllables));
            return;
        }
    }
}
