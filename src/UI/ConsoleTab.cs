using System.Numerics;
using ImGuiNET;
using Raylib_cs;
using VRCUFM.Core;

namespace VRCUFM.UI;

/// <summary>In-app log viewer: shows captured Console output with a filter box.</summary>
public static class ConsoleTab
{
    private static string _filter = "";

    public static void Draw(int sw, int sh)
    {
        // Toolbar: filter + actions
        ImGui.SetNextItemWidth(sw * 0.4f);
        ImGui.InputText("Filter##console", ref _filter, 128);
        ImGui.SameLine();
        if (ImGui.SmallButton("Copy All##consolecopy"))
        {
            ImGui.SetClipboardText(string.Join("\n", Filtered()));
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("Clear##consoleclear"))
            AppLog.Clear();
        ImGui.SameLine();
        ImGui.TextDisabled($"{Filtered().Length} line(s)");

        ImGui.Spacing();

        var lines = Filtered();

        // Scrolling log panel
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        float panelH = sh - ImGui.GetCursorPosY() - 20;
        ImGui.BeginChild("##console_list", new Vector2(-1, Math.Max(80f, panelH)),
            ImGuiChildFlags.Borders, ImGuiWindowFlags.HorizontalScrollbar);

        if (lines.Length == 0)
        {
            ImGui.TextColored(UITheme.SubText, _filter.Length > 0 ? "No lines match the filter." : "No log output yet.");
        }
        else
        {
            // Draw the most recent lines last so the tail is visible; auto-scroll to bottom.
            bool nearBottom = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - ImGui.GetTextLineHeightWithSpacing() * 2f;
            foreach (var line in lines)
                ColoredLine(line);
            if (nearBottom)
                ImGui.SetScrollHereY(1.5f);
        }

        ImGui.EndChild();
        ImGui.PopStyleColor(2);
    }

    /// <summary>Colors a log line by its leading tag / severity keyword.</summary>
    private static void ColoredLine(string line)
    {
        var text = line.Length > 0 ? line : " ";

        Vector4 color;
        // Detect failure-ish keywords first (red), then known good tags, else default.
        if (line.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("error", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("exception", StringComparison.OrdinalIgnoreCase))
        {
            color = UITheme.Danger;
        }
        else if (line.StartsWith("[OK]", StringComparison.Ordinal) ||
                 line.Contains("success", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("completed", StringComparison.OrdinalIgnoreCase))
        {
            color = UITheme.Success;
        }
        else if (line.StartsWith('[') && line.Length > 1 && line[1] != ']')
        {
            // Bracketed tag like [AutoGroup], [TRAY], [AUTH] -> accent.
            int end = line.IndexOf(']');
            string tag = end > 1 ? line[1..end] : "";
            color = tag switch
            {
                "AUTH" or "TRAY" or "SCHEDULER" or "VRCNext" or "VRCX" or "VRCX-0" or "VRCNextMeet" => new Vector4(0.55f, 0.5f, 0.75f, 1f),
                "AutoGroup" or "AutoDecline" or "LIMIT-TRIGGER" => UITheme.Accent,
                _ => UITheme.Text
            };
        }
        else
        {
            color = UITheme.Text;
        }

        ImGui.TextColored(color, text);
    }

    private static string[] Filtered()
    {
        var all = AppLog.Snapshot();
        if (string.IsNullOrWhiteSpace(_filter)) return all;
        var needle = _filter.Trim().ToLowerInvariant();
        return all.Where(l => l.ToLowerInvariant().Contains(needle)).ToArray();
    }
}
