using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// llama.cpp and cloud Gemma send one JSON delta per SSE event. Network chunks may split a
// Chinese character, a line ending, or the event itself.
internal sealed class Chapter2LocalReplyStream : DownloadHandlerScript
{
    [Serializable] sealed class Part { public string content; }
    [Serializable] sealed class Choice { public Part delta, message; public string finish_reason; }
    [Serializable] sealed class Packet { public Choice[] choices; }

    readonly MemoryStream line = new MemoryStream();
    readonly StringBuilder eventData = new StringBuilder();
    readonly StringBuilder bufferedJson = new StringBuilder();
    readonly StringBuilder answer = new StringBuilder();
    bool sawEvent, finished, invalid;
    readonly bool cloud;
    public Chapter2LocalReplyStream(bool cloud = false) { this.cloud = cloud; }

    public int Length => invalid ? 0 : answer.Length;
    public string Text => answer.ToString();

    protected override bool ReceiveData(byte[] data, int dataLength)
    {
        int start = 0;
        while (start < dataLength)
        {
            int newline = Array.IndexOf(data, (byte)'\n', start, dataLength - start);
            if (newline < 0)
            {
                line.Write(data, start, dataLength - start);
                break;
            }
            line.Write(data, start, newline - start);
            EndLine();
            start = newline + 1;
        }
        return true;
    }

    protected override void CompleteContent()
    {
        if (line.Length > 0) EndLine();
        EndEvent();
    }

    void EndLine()
    {
        var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length).TrimEnd('\r');
        line.SetLength(0);
        if (text.StartsWith("data:", StringComparison.Ordinal))
        {
            sawEvent = true;
            if (eventData.Length > 0) eventData.Append('\n');
            eventData.Append(text.Substring(5).TrimStart(' '));
        }
        else if (text.Length == 0) EndEvent();
        else if (!sawEvent && (bufferedJson.Length > 0 || text.TrimStart().StartsWith("{", StringComparison.Ordinal)))
            bufferedJson.AppendLine(text); // Some compatible servers always return a single JSON reply.
    }

    void EndEvent()
    {
        if (eventData.Length == 0) return;
        string payload = eventData.ToString();
        eventData.Clear();
        if (!cloud && payload == "[DONE]") { finished = true; return; }
        if (finished || invalid) return;
        try
        {
            if (cloud)
            {
                invalid = !Chapter2CloudGemma.ReadStreamPart(payload, answer, out finished);
                return;
            }
            var packet = JsonUtility.FromJson<Packet>(payload);
            if (packet?.choices == null) { invalid = true; return; }
            if (packet.choices.Length == 0) return; // Usage-only event.
            var choice = packet.choices[0];
            if (choice == null) { invalid = true; return; }
            answer.Append(choice.delta?.content);
            if (!string.IsNullOrEmpty(choice.finish_reason))
            {
                finished = choice.finish_reason == "stop" || choice.finish_reason == "length";
                invalid = !finished;
            }
        }
        catch (ArgumentException) { invalid = true; }
    }

    public string FinalText()
    {
        if (!sawEvent)
        {
            if (!cloud) return ReadBuffered(bufferedJson.ToString());
            if (Chapter2CloudGemma.TryReadAnswer(bufferedJson.ToString(), out var text, out _)) return text;
            throw new FormatException("Invalid cloud reply.");
        }
        if (invalid || !finished) throw new FormatException("Incomplete NPC reply.");
        return Text;
    }

    public static string ReadBuffered(string json)
    {
        var packet = JsonUtility.FromJson<Packet>(json);
        return packet?.choices != null && packet.choices.Length > 0 ? packet.choices[0]?.message?.content : null;
    }
}
