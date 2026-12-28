using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ImGuiNET;
using Raylib_cs;
using VRCUFM.AppSystem;
using VRCUFM.Core;
using VRCUFM.Filesystem;
using VRCUFM.VRChat;
using File = System.IO.File;

namespace VRCUFM.UI;
public static class LoginScreen
{
public static void Draw()
    {
        int sw = Raylib.GetScreenWidth();
        int sh = Raylib.GetScreenHeight();
        float formW = Math.Min(360f, sw * 0.85f);
        float formH = 310f;
        float ox = (sw - formW) * 0.5f;
        float oy = (sh - formH) * 0.5f;
        float pad = 20f;
        float fieldW = formW - pad * 2;

        ImGui.SetCursorPos(new Vector2(ox, oy));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        ImGui.BeginChild("##login_card", new Vector2(formW, formH), ImGuiChildFlags.Borders);

        var dl = ImGui.GetWindowDrawList();
        var cp = ImGui.GetCursorScreenPos();
        dl.AddRect(new Vector2(cp.X + formW * 0.5f - 20f, cp.Y + 10), new Vector2(cp.X + formW * 0.5f + 20f, cp.Y + 50),
            ImGui.GetColorU32(UITheme.Accent), 12f, ImDrawFlags.RoundCornersAll, 1f);
        dl.AddText(new Vector2(cp.X + formW * 0.5f - 10f, cp.Y + 18), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f)), "V");
        ImGui.SetCursorScreenPos(new Vector2(cp.X + formW * 0.5f - ImGui.CalcTextSize("VRChat Unfriend Manager").X * 0.5f, cp.Y + 64));
        ImGui.TextColored(UITheme.Text, "VRChat Unfriend Manager");
        ImGui.SetCursorScreenPos(new Vector2(cp.X + formW * 0.5f - ImGui.CalcTextSize("Sign in to your account").X * 0.5f, cp.Y + 86));
        ImGui.TextColored(UITheme.SubText, "Sign in to your account");
        ImGui.Spacing();

        bool isSigningIn = Program.status == "Signing in...";
        bool isErr = !isSigningIn && (Program.status.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
                                      Program.status.Contains("wrong", StringComparison.OrdinalIgnoreCase) ||
                                      Program.status.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                                      Program.status.Contains("expired", StringComparison.OrdinalIgnoreCase) ||
                                      Program.status.Contains("cookie", StringComparison.OrdinalIgnoreCase));

        var statusColor = isSigningIn ? new Vector4(0.7f, 0.7f, 0.3f, 1f)
                        : isErr ? new Vector4(1f, 0.3f, 0.3f, 1f)
                        : new Vector4(0.5f, 0.5f, 0.6f, 1f);

        ImGui.SetCursorPosX(pad);
        if (isSigningIn)
        {
            int dots = (int)(ImGui.GetTime() * 2) % 4;
            ImGui.TextColored(statusColor, "Signing in" + new string('.', dots));
        }
        else ImGui.TextColored(statusColor, Program.status);

        ImGui.Spacing();

        ImGui.SetCursorPosX(pad);
        ImGui.TextDisabled("VRChat account login");
        ImGui.Spacing();

        if (string.IsNullOrEmpty(Program.user) && !string.IsNullOrEmpty(Program.config.Username))
            Program.user = Program.config.Username;

        ImGui.SetCursorPosX(pad);
        ImGui.TextDisabled("Username");
        ImGui.SetCursorPosX(pad);
        ImGui.SetNextItemWidth(fieldW);
        ImGui.InputText("##user", ref Program.user, 100);

        ImGui.Spacing();

        ImGui.SetCursorPosX(pad);
        ImGui.TextDisabled("Password");
        ImGui.SetCursorPosX(pad);
        ImGui.SetNextItemWidth(fieldW);
        ImGui.InputText("##pass", ref Program.pass, 100, ImGuiInputTextFlags.Password);

        ImGui.Spacing();

        ImGui.SetCursorPosX(pad);
        ImGui.Checkbox("Remember me", ref Program.remember);
        ImGui.Spacing();
        ImGui.SetCursorPosX(pad);
        ImGui.TextDisabled("Adding an account here saves it automatically in Manage accounts.");

        bool canLogin = !Program.working && !isSigningIn && !string.IsNullOrWhiteSpace(Program.user) && !string.IsNullOrWhiteSpace(Program.pass);

        ImGui.Spacing();
        ImGui.SetCursorPosX(pad);
        if (!canLogin) ImGui.BeginDisabled();
        if (UIWidgets.Button("Login", new Vector2(fieldW, 36)))
        {
            Program.working = true;
            Program.status = "Signing in...";
            _ = Task.Run(async () =>
            {
                var loginUser = Program.user.Trim();
                var loginPass = Program.pass;
                var profile = Program.Accounts.EnsureProfileForLogin(loginUser);
                if (profile.Id != Program.CurrentAccountId)
                {
                    await Program.SwitchAccountAsync(profile.Id);
                    Program.user = loginUser;
                    Program.pass = loginPass;
                }
                var (success, name, error) = await Program.api.LoginWithCredentialsAsync(loginUser, loginPass);
                if (success && name != null)
                {
                    Program.loggedInAs = name;
                    Program.isLoggedIn = true;
                    Program.sessionRestored = true;
                    if (Program.remember)
                    {
                        Program.config.Username = Program.user;
                        Program.config.EncodedPassword = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Program.pass));
                        Program.config.RememberMe = true;
                        Program.SaveConfig();
                    }
                    await Program.Refresh();
                    if (Program.config.AutoDeclineFriendRequests) SchedulerService.StartAutoDeclineChecker();
                    if (Program.config.AutoGroupEnabled) AutoGroupService.Start();
                    Program.status = $"Logged in as {name}";
                }
                else Program.status = error ?? "Login failed";
                Program.working = false;
            });
        }
        if (!canLogin) ImGui.EndDisabled();
        ImGui.PopStyleColor(2);

        ImGui.EndChild();
    }
}
