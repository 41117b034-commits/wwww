using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Word offsets from the same synthesis request and the unedited audio clip.
internal static class ChineseReplyTiming
{
    [Serializable] sealed class Word
    {
        public string text;
        public long offset, duration;
    }

    public static float[] Read(string line, AudioClip clip, string metadata)
    {
        var voiced = VoicedBlocks(clip);
        if (voiced != null && voiced.Count == 0) return null;
        if (voiced == null) voiced = new List<float>();
        float length = clip.length;
        var starts = new float[line.Length];
        int cursor = 0;
        float lastEnd = 0f;
        float? offsetCorrection = null;
        if (File.Exists(metadata))
        {
            try
            {
                foreach (string json in File.ReadLines(metadata))
                {
                    var word = JsonUtility.FromJson<Word>(json);
                    if (string.IsNullOrEmpty(word?.text)) continue;
                    int index = line.IndexOf(word.text, cursor, StringComparison.OrdinalIgnoreCase);
                    if (index < 0) continue;
                    float offset = word.offset / 10000000f;
                    // MP3 decoding can leave extra lead-in before the first word.
                    bool firstWord = !offsetCorrection.HasValue && OnlyPunctuation(line, index);
                    if (!offsetCorrection.HasValue)
                        offsetCorrection = firstWord && voiced.Count > 0 ? voiced[0] - offset : 0f;
                    float start = Mathf.Clamp(offset + offsetCorrection.Value, lastEnd, length);
                    float end = Mathf.Clamp(start + word.duration / 10000000f, start, length);
                    Fill(starts, cursor, index, firstWord ? start : lastEnd, start, voiced);
                    cursor = index + word.text.Length;
                    Fill(starts, index, cursor, start, end, voiced);
                    lastEnd = end;
                }
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                // A usable recording can still be followed using its playback clock.
            }
        }
        Fill(starts, cursor, starts.Length, lastEnd, length, voiced);
        return starts;
    }

    static bool OnlyPunctuation(string line, int end)
    {
        for (int i = 0; i < end; i++)
            if (!char.IsPunctuation(line[i]) && !char.IsWhiteSpace(line[i])) return false;
        return true;
    }

    static List<float> VoicedBlocks(AudioClip clip)
    {
        var blocks = new List<float>();
        int size = Mathf.Max(1, clip.frequency / 100);
        var pcm = new float[clip.samples * clip.channels];
        if (!clip.GetData(pcm, 0)) return null;
        for (int frame = 0; frame < clip.samples; frame += size)
        {
            int end = Mathf.Min(frame + size, clip.samples) * clip.channels;
            for (int i = frame * clip.channels; i < end; i++)
            {
                if (Mathf.Abs(pcm[i]) < .0015f) continue;
                blocks.Add((float)frame / clip.frequency);
                break;
            }
        }
        return blocks;
    }

    static void Fill(float[] times, int first, int end, float from, float to, List<float> voiced)
    {
        if (first == end) return;
        int a = voiced.BinarySearch(from), b = voiced.BinarySearch(to);
        if (a < 0) a = ~a;
        if (b < 0) b = ~b;
        for (int i = first; i < end; i++)
        {
            float fraction = (float)(i - first) / (end - first);
            times[i] = a < b ? voiced[a + (int)(fraction * (b - a))] : Mathf.Lerp(from, to, fraction);
        }
    }

    public static int VisibleCharacters(string line, float[] starts, float seconds)
    {
        if (starts == null) return 0;
        int count = 0;
        while (count < starts.Length && starts[count] <= seconds) count++;
        if (count < line.Length && char.IsLowSurrogate(line[count])) count++;
        return count;
    }
}
