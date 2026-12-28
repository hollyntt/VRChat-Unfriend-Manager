using System.Text;

namespace VRCUFM.Core;

/// <summary>
/// Thread-safe in-memory ring buffer that captures application log lines (via a
/// redirected Console) so they can be surfaced in the in-app Console tab.
/// </summary>
public static class AppLog
{
    private const int MaxLines = 5000;

    private static readonly object Gate = new();
    private static readonly Queue<string> Lines = new();

    /// <summary>Writes a line into the buffer. Safe to call from any thread.</summary>
    public static void Append(string? line)
    {
        lock (Gate)
        {
            Lines.Enqueue(line ?? "");
            while (Lines.Count > MaxLines) Lines.Dequeue();
        }
    }

    /// <summary>Returns a snapshot of the current buffer, oldest first.</summary>
    public static string[] Snapshot()
    {
        lock (Gate)
        {
            return Lines.ToArray();
        }
    }

    public static void Clear()
    {
        lock (Gate) Lines.Clear();
    }

    /// <summary>
    /// A <see cref="TextWriter"/> that forwards every line into the buffer.
    /// Installed via <c>Console.SetOut</c> so existing <c>Console.WriteLine</c>
    /// calls are captured with no per-call-site changes.
    ///
    /// Lines are accumulated in a small buffer and only committed on newline so
    /// that <c>Console.Write</c> (no newline) fragments don't produce junk.
    /// </summary>
    public sealed class SinkWriter : TextWriter
    {
        private readonly StringBuilder _pending = new();

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value)
        {
            _pending.Append(value);
        }

        public override void Write(string? value)
        {
            if (string.IsNullOrEmpty(value)) return;
            // Console.Write fragments (no newline) are appended and committed on
            // the next newline so partial writes don't produce junk lines.
            _pending.Append(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            if (count <= 0) return;
            _pending.Append(buffer, index, count);
        }

        public override void WriteLine() => Commit();

        public override void WriteLine(string? value)
        {
            if (!string.IsNullOrEmpty(value)) _pending.Append(value);
            Commit();
        }

        public override void WriteLine(char value)
        {
            _pending.Append(value);
            Commit();
        }

        private void Commit()
        {
            if (_pending.Length == 0) return;
            string line = _pending.ToString().TrimEnd('\r', '\n');
            _pending.Clear();
            AppLog.Append(line);
        }
    }
}
