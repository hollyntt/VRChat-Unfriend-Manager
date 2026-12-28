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

/// <summary>XOSC-style shell: sidebar nav + animated content pages.</summary>
public static class UIRenderer
{
    public static void ApplyTheme() => UITheme.ApplyTheme();

    public static void DrawSetupScreen() => SetupScreen.Draw();
    public static void DrawLoginScreen() => LoginScreen.Draw();
    public static void DrawAutoUnfriendConfirmDialog() => AutoUnfriendDialog.Draw();

    public static void DrawMainUI()
    {
        UITheme.ApplyTheme();
        int w = Raylib.GetScreenWidth();
        int h = Raylib.GetScreenHeight();
        float sw = UITheme.SidebarWidth;

        // Sidebar
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Sidebar);
        ImGui.BeginChild("##sidebar", new Vector2(sw, h), ImGuiChildFlags.Borders);

        var dl = ImGui.GetWindowDrawList();
        var sp = ImGui.GetWindowPos();

        // Logo block: rounded accent tile + "V" + wordmark
        dl.AddRectFilled(new Vector2(sp.X + 14, sp.Y + 16), new Vector2(sp.X + 50, sp.Y + 52), ImGui.GetColorU32(UITheme.Accent));
        dl.AddText(new Vector2(sp.X + 24, sp.Y + 26), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f)), "V");
        ImGui.SetCursorScreenPos(new Vector2(sp.X + 60, sp.Y + 18));
        ImGui.TextColored(UITheme.Text, "VRCUFM");
        ImGui.SetCursorScreenPos(new Vector2(sp.X + 60, sp.Y + 38));
        ImGui.TextColored(UITheme.SubText, "v" + Program.AppVersion);
        ImGui.Dummy(new Vector2(0, 40));

        for (int i = 0; i < UIShared.NavLabels.Length; i++)
        {
            bool active = UIAnim.Page == i;
            ImGui.SetCursorPosX(12);
            if (UIWidgets.NavButton(UIShared.NavLabels[i], active, new Vector2(sw - 24, 36)))
                UIAnim.RequestPage(i);
            ImGui.Dummy(new Vector2(0, 4));
        }

        // Bottom actions
        float bottom = ImGui.GetWindowHeight() - 128;
        if (bottom > ImGui.GetCursorPosY())
            ImGui.SetCursorPosY(bottom);

        if (Program.working)
        {
            var spinner = new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.6f + 0.4f * (float)Math.Sin(ImGui.GetTime() * 6));
            dl.AddCircle(new Vector2(sp.X + 20, sp.Y + bottom + 10), 4, ImGui.GetColorU32(spinner));
            ImGui.SetCursorScreenPos(new Vector2(sp.X + 34, sp.Y + bottom + 4));
            ImGui.TextColored(UITheme.SubText, "Working...");
            bottom += 28;
        }

        ImGui.SetCursorPosX(12);
        if (UIWidgets.NavButton("Refresh", false, new Vector2(sw - 24, 32)) && !Program.working)
            _ = Task.Run(Program.Refresh);

        ImGui.SetCursorPosX(12);
        if (UIWidgets.NavButton("Logout", false, new Vector2(sw - 24, 32)))
        {
            try { File.Delete(Paths.CookieFile); } catch { }
            Program.config.Cookie = "";
            Program.SaveConfig();
            Program.api = new APIService();
            Program.friends.Clear(); Program.favorites.Clear(); Program.selected.Clear();
            Program.incomingFriendRequests.Clear();
            Program.autoCts?.Cancel();
            Program.autoCts = null;
            Program.autoDeclineCts?.Cancel();
            Program.autoDeclineCts = null;
            Program.pendingAutoConfirm = false;
            lock (Program.autoConfirmLock)
            {
                Program.autoConfirmTcs?.TrySetResult(false);
                Program.autoConfirmTcs = null;
            }
            AutoGroupService.Stop();
            Program.loggedInAs = ""; Program.isLoggedIn = false; Program.sessionRestored = false;
            Program.user = ""; Program.pass = "";
            Program.status = "Logged out";
        }

        ImGui.EndChild();
        ImGui.PopStyleColor();

        // Content
        ImGui.SameLine(0, 0);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Bg);
        ImGui.BeginChild("##content", new Vector2(w - sw, h), ImGuiChildFlags.Borders);

        ImGui.Dummy(new Vector2(0, 20));
        ImGui.SetCursorPosX(24);
        ImGui.TextColored(UITheme.Text, UIShared.NavLabels[Math.Clamp(UIAnim.Page, 0, UIShared.NavLabels.Length - 1)]);
        if (!string.IsNullOrEmpty(Program.status))
        {
            ImGui.SameLine();
            ImGui.Spacing();
            ImGui.TextColored(UITheme.SubText, Program.status);
        }
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0, 12));

        float contentH = ImGui.GetContentRegionAvail().Y - 8;
        ImGui.BeginChild("##page", new Vector2(-1, contentH), ImGuiChildFlags.Borders);

        UIAnim.BeginPageContent();
        ImGui.SetCursorPosX(16);
        ImGui.BeginGroup();
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X - 24);

        int page = UIAnim.Page;
        int cw = (int)(w - sw);
        int ch = h;
        switch (page)
        {
            case 0: FriendsTab.Draw(cw, ch); break;
            case 1: GroupsTab.Draw(cw, ch); break;
            case 2: FriendRequestsTab.Draw(cw, ch); break;
            case 3: SettingsTab.Draw(); break;
        }

        ImGui.PopItemWidth();
        ImGui.EndGroup();
        UIAnim.EndPageContent();

        ImGui.EndChild(); // page
        ImGui.EndChild(); // content
        ImGui.PopStyleColor();

        // Toasts on top of everything
        UIWidgets.DrawToasts();
    }
}
