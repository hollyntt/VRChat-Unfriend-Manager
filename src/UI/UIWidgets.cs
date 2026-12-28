using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using Raylib_cs;
using VRCUFM.AppSystem;
using VRCUFM.Core;
using VRCUFM.Filesystem;
using VRCUFM.VRChat;
using File = System.IO.File;

namespace VRCUFM.UI;

public static class UIWidgets
{
    static readonly Vector4 ToastBg = new(0.12f, 0.11f, 0.17f, 0.96f);
    static readonly Vector4 ToastBorder = new(0.25f, 0.23f, 0.38f, 0.8f);

    public static void Card(string title, Action body)
    {
        ImGui.TextColored(UITheme.Accent, title);
        ImGui.Dummy(new Vector2(0, 6));

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        ImGui.BeginChild("##card_" + title, new Vector2(ImGui.GetContentRegionAvail().X, 0),
            ImGuiChildFlags.Borders | ImGuiChildFlags.AutoResizeY);

        ImGui.Dummy(new Vector2(0, 8));
        float pad = 14f;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + pad);
        ImGui.BeginGroup();
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X - pad);
        body();
        ImGui.PopItemWidth();
        ImGui.EndGroup();
        ImGui.Dummy(new Vector2(0, 8));

        ImGui.EndChild();
        ImGui.PopStyleColor(2);
        ImGui.Dummy(new Vector2(0, 12));
    }

    /// <summary>Content-sized rounded card background; pair with <see cref="CardEnd"/>.
    /// The child auto-resizes to its content — the height parameter is only a minimum,
    /// so passing the full available height would force the card to grow huge.</summary>
    public static float CardBegin(string label, float pad = 14f, float minH = 0f)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        ImGui.BeginChild(label, new Vector2(ImGui.GetContentRegionAvail().X, minH),
            ImGuiChildFlags.Borders | ImGuiChildFlags.AutoResizeY);
        ImGui.Dummy(new Vector2(0, pad * 0.5f));
        return pad;
    }

    public static void CardEnd(float pad = 14f)
    {
        ImGui.Dummy(new Vector2(0, pad * 0.5f));
        ImGui.EndChild();
        ImGui.PopStyleColor(2);
        ImGui.Dummy(new Vector2(0, 10));
    }

    /// <summary>Uppercase-style section heading with a subtle accent underline.</summary>
    public static void SectionHeader(string title, string? sub = null)
    {
        ImGui.TextColored(UITheme.Text, title);
        if (sub != null)
        {
            ImGui.SameLine();
            ImGui.Spacing();
            ImGui.TextDisabled(sub);
        }
        ImGui.Spacing();
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        dl.AddRectFilled(p, p + new Vector2(36, 2), ImGui.GetColorU32(UITheme.Accent));
        dl.AddRect(p + new Vector2(38, 1), p + new Vector2(ImGui.GetContentRegionAvail().X, 1), ImGui.GetColorU32(UITheme.CardBorder));
        ImGui.Dummy(new Vector2(0, 2));
        ImGui.Spacing();
    }

    /// <summary>Filled pill button. Pass <paramref name="color"/> null for the default accent.</summary>
    public static bool Button(string label, Vector2 size, Vector4? color = null)
    {
        var c = color ?? UITheme.Accent;
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(c.X, c.Y, c.Z, 0.45f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(c.X, c.Y, c.Z, 0.7f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, c);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 6f);
        bool clicked = ImGui.Button(label, size);
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(3);
        return clicked;
    }

    public static bool DangerButton(string label, Vector2 size) =>
        Button(label, size, new Vector4(UITheme.Danger.X, UITheme.Danger.Y, UITheme.Danger.Z, 0.9f));

    public static bool NavButton(string label, bool active, Vector2 size)
    {
        if (active)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.22f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.30f));
            ImGui.PushStyleColor(ImGuiCol.Text, UITheme.Accent);
        }
        else
        {
            ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.10f));
            ImGui.PushStyleColor(ImGuiCol.Text, UITheme.Text);
        }
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.28f));
        bool clicked = ImGui.Button(label, size);
        ImGui.PopStyleColor(4);
        return clicked;
    }

    /// <summary>Bottom-right toast stack; fades out over its last 0.5 s. Draws above content.</summary>
    public static void DrawToasts()
    {
        if (Program.Toasts.Count == 0) return;

        var dl = ImGui.GetWindowDrawList();
        int w = Raylib.GetScreenWidth();
        float y = Raylib.GetScreenHeight() - 16f;
        for (int i = Program.Toasts.Count - 1; i >= 0; i--)
        {
            var t = Program.Toasts[i];
            t.Remaining -= ImGui.GetIO().DeltaTime;
            if (t.Remaining <= 0f) { Program.Toasts.RemoveAt(i); continue; }
            if (i < Program.Toasts.Count - 1) continue; // older toasts shift up when the newest expires
            // Opaque for the first 3.5s, fades over the last 0.5s
            float fade = Math.Min(1f, t.Remaining / 0.5f);
            y -= DrawOneToast(t, w, y, fade);
        }
    }

    static float DrawOneToast(ToastItem t, int w, float y, float fade)
    {
        var dl = ImGui.GetWindowDrawList();
        var bg = new Vector4(ToastBg.X, ToastBg.Y, ToastBg.Z, ToastBg.W * fade);
        var border = new Vector4(ToastBorder.X, ToastBorder.Y, ToastBorder.Z, ToastBorder.W * fade);

        string msg = t.Msg.Length > 72 ? t.Msg.Substring(0, 69) + "..." : t.Msg;
        float textW = Math.Min(ImGui.CalcTextSize(t.Title).X, w * 0.5f);
        float msgW = Math.Min(ImGui.CalcTextSize(msg).X, w * 0.5f);
        float boxW = Math.Min(Math.Max(textW, msgW) + 56f, w * 0.6f);
        float boxH = 44f;
        var p = new Vector2(w - boxW - 14f, y - boxH - 4f);

        uint bgU32 = ImGui.GetColorU32(bg);
        uint borderU32 = ImGui.GetColorU32(border);
        var accent = new Vector4(t.TextCol.X, t.TextCol.Y, t.TextCol.Z, t.TextCol.W * fade);
        uint accentU32 = ImGui.GetColorU32(accent);
        uint titleU32 = ImGui.GetColorU32(new Vector4(t.TextCol.X, t.TextCol.Y, t.TextCol.Z, 1f * fade));
        uint subU32 = ImGui.GetColorU32(new Vector4(UITheme.SubText.X, UITheme.SubText.Y, UITheme.SubText.Z, UITheme.SubText.W * fade));

        dl.AddRect(p, p + new Vector2(boxW, boxH), bgU32, 8f, ImDrawFlags.RoundCornersAll, 1f);
        dl.AddRect(p + new Vector2(1, 1), p + new Vector2(boxW - 1, boxH - 1), borderU32, 7f, ImDrawFlags.RoundCornersAll, 1f);
        dl.AddRectFilled(p + new Vector2(0, 8), p + new Vector2(3, boxH - 8), accentU32, 2f);
        dl.AddText(new Vector2(p.X + 14, p.Y + 5), titleU32, t.Title);
        dl.AddText(new Vector2(p.X + 14, p.Y + 23), subU32, msg);
        return boxH + 4f;
    }
}
