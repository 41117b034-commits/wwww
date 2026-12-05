using System;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

public sealed class Chapter2Dictation
{
    public bool Listening { get; private set; }
    public string Partial { get; private set; } = "";
    string idleHint = "可用鍵盤打字，或按右手 B 開啟語音。";
    public string Hint => Listening
        ? (string.IsNullOrEmpty(Partial) ? "正在聆聽，請說出問題。右手 B 暫停語音。" : "聽到：" + Partial)
        : idleHint;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    DictationRecognizer recognizer;
#endif

    public void Start(Action<string> append)
    {
        Stop();
        idleHint = "語音目前無法使用，可用鍵盤打字。右手 B 可重試。";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            var session = new DictationRecognizer();
            recognizer = session;
            session.DictationHypothesis += text => { if (recognizer == session) Partial = text; };
            session.DictationResult += (text, confidence) =>
            {
                if (recognizer != session) return;
                Partial = "";
                if (!string.IsNullOrWhiteSpace(text)) append(text);
            };
            session.DictationError += (message, code) =>
            {
                if (recognizer == session) { Listening = false; Partial = ""; }
            };
            session.DictationComplete += cause =>
            {
                if (recognizer != session) return;
                Listening = false;
                Partial = "";
                if (cause == DictationCompletionCause.TimeoutExceeded || cause == DictationCompletionCause.Complete)
                    idleHint = "語音已暫停。右手 B 再說一次，或用鍵盤打字。";
            };
            Listening = true;
            session.Start();
            if (session.Status == SpeechSystemStatus.Failed) Stop();
        }
        catch (Exception) { Stop(); idleHint = "語音目前無法使用，可用鍵盤打字。右手 B 可重試。"; }
#endif
    }

    public void Pause()
    {
        Stop();
        idleHint = "語音已暫停。右手 B 繼續，或用鍵盤打字。";
    }

    public void Stop()
    {
        Listening = false;
        Partial = "";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        var session = recognizer;
        recognizer = null;
        if (session != null)
        {
            try { if (session.Status == SpeechSystemStatus.Running) session.Stop(); }
            catch (InvalidOperationException) { }
            catch (UnityEngine.UnityException) { }
            finally { session.Dispose(); }
        }
#endif
    }
}
