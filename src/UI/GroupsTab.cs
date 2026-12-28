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
public static class GroupsTab
{
public static void Draw(int sw, int sh)
    {
    UIWidgets.SectionHeader("Favorite Groups", "Membership is managed inside VRChat; toggles exclude groups from the Friends list");

    if (UIWidgets.Button("Refresh Groups", new Vector2(130, 30))) _ = Program.Refresh();
        ImGui.SameLine();
    ImGui.TextDisabled($"{Program.favByGroup.Count} group(s) detected, {Program.favGroupNames.Count} named");
        ImGui.Spacing();

        if (Program.favByGroup.Count == 0)
        {
        ImGui.TextColored(UITheme.Warning, "No favorite groups found.");
            return;
        }

        float colW = Math.Max((sw - 50f) / Math.Max(Program.favByGroup.Count, 1), 180f);

        foreach (var tag in Program.favByGroup.Keys.OrderBy(t => t))
        {
            var ids = Program.favByGroup[tag];
            string displayName = Program.favGroupNames.TryGetValue(tag, out var n) ? n : tag;
            bool excluded = Program.config.ExcludedFavGroups.Contains(tag);

            ImGui.BeginGroup();
        ImGui.TextColored(UITheme.Accent, displayName.Replace("&", "&&"));
            ImGui.SameLine();
        ImGui.TextDisabled($"({ids.Count})");
        ImGui.SameLine(0, 10);
            if (ImGui.Checkbox($"Exclude##{tag}", ref excluded))
            {
                if (excluded) { if (!Program.config.ExcludedFavGroups.Contains(tag)) Program.config.ExcludedFavGroups.Add(tag); }
                else Program.config.ExcludedFavGroups.Remove(tag);
                Program.SaveConfig();
            }

            float cardH = Math.Min(ids.Count * (ImGui.GetTextLineHeightWithSpacing() + 6) + 12, sh * 0.5f);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        ImGui.BeginChild($"##grp_{tag}", new Vector2(colW, cardH), ImGuiChildFlags.Borders);

        foreach (var id in ids)
        {
            var f = Program.friends.FirstOrDefault(x => x.Id == id);
            if (f != null)
                {
                var tex = TextureCache.RequestTexture(f.ThumbnailUrl);
                if (tex.HasValue && tex.Value.Id != 0)
                    ImGui.Image((nint)tex.Value.Id, new Vector2(24, 24));
                    else
                    {
                    var dl = ImGui.GetWindowDrawList();
                    var p = ImGui.GetCursorScreenPos();
                    dl.AddRect(p, p + new Vector2(24, 24), ImGui.GetColorU32(new Vector4(0.2f, 0.2f, 0.3f, 1f)), 5f, ImDrawFlags.RoundCornersAll, 1f);
                    dl.AddText(p + new Vector2(9, 5), ImGui.GetColorU32(new Vector4(0.5f, 0.5f, 0.6f, 1f)), "?");
                    ImGui.Dummy(new Vector2(24, 24));
                    }
                ImGui.SameLine();
                ImGui.Text(f.DisplayName);
                ImGui.SameLine();
                ImGui.TextDisabled($"  {Program.FormatTimeSpent(f.TimeSpentMs)}");
            }
            else
            {
                ImGui.TextDisabled(id);
                }
        }

            ImGui.EndChild();
        ImGui.PopStyleColor(2);
            ImGui.EndGroup();
            ImGui.SameLine(0, 12);
        }
        ImGui.NewLine();
    }
}
