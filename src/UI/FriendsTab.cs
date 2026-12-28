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
public static class FriendsTab
{
    static string _friendsSearchLive = "";
    static string _friendsSearchApplied = "";
    static float _friendsSearchCd;
    static string _noteBuffer = "";
    static string _lastNoteUserId = "";
    static bool _openUnfriendConfirm;

public static void Draw(int sw, int sh)
    {
        ImGui.Spacing();

        // -- Stats Panel ------------------------------------------------------
        if (Program.config.ShowStatsPanel && Program.friends.Count > 0)
        {
            var stats = FriendsManager.CalculateStats(Program.friends, Program.favorites, Program.favByGroup);
            // Compact single-line strip (matches the pre-overhead density).
            ImGui.TextColored(UITheme.Accent, "Friend Stats");
            ImGui.SameLine();
            ImGui.TextDisabled($"  Total: {stats.TotalFriends}  |  Online: {stats.OnlineFriends}  |  Inactive: {stats.InactiveFriends}  |  Ghosts: {stats.GhostFriends}  |  Favorites: {stats.FavoritesCount}");
            ImGui.TextDisabled($"Avg time together: {Program.FormatTimeSpent((long)stats.AverageTimeTogetherMs)}  |  Total: {Program.FormatTimeSpent(stats.TotalTimeTogetherMs)}");
            ImGui.Spacing();
        }

        if (ImGui.Checkbox("Hide Favorites", ref Program.hideFavs))
        { Program.config.ExcludeFavorites = Program.hideFavs; Program.SaveConfig(); }

        ImGui.SameLine(0, 20);
        if (ImGui.Checkbox("Inactive >", ref Program.inactiveOn))
        { Program.config.InactiveEnabled = Program.inactiveOn; Program.SaveConfig(); }
        if (Program.inactiveOn)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(70f);
            if (ImGui.DragInt("##iv", ref Program.inactiveVal, 1f, 1, 9999, "%d"))
            { if (Program.inactiveVal < 1) Program.inactiveVal = 1; Program.config.InactiveValue = Program.inactiveVal; Program.SaveConfig(); }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(80f);
            if (ImGui.Combo("##iu", ref Program.inactiveUnit, Program.units, Program.units.Length))
            { Program.config.InactiveUnitIndex = Program.inactiveUnit; Program.SaveConfig(); }
            ImGui.SameLine();
            var inCutoff = Program.inactiveUnit switch
            {
                0 => DateTime.UtcNow.AddDays(-Program.inactiveVal),
                1 => DateTime.UtcNow.AddMonths(-Program.inactiveVal),
                _ => DateTime.UtcNow.AddYears(-Program.inactiveVal)
            };
            int inMatch = Program.friends.Count(f =>
                (!Program.hideFavs || !Program.favorites.Contains(f.Id)) &&
                (string.IsNullOrEmpty(f.LastLogin) ||
                 !DateTime.TryParse(f.LastLogin, out var lastLogin) || lastLogin.ToUniversalTime() < inCutoff));
            ImGui.TextColored(new Vector4(0.4f, 0.9f, 0.5f, 1f), $"({inMatch} match)");
        }

        if (ImGui.Checkbox("Together <", ref Program.togetherOn))
        { Program.config.TogetherFilterEnabled = Program.togetherOn; Program.SaveConfig(); }
        if (Program.togetherOn)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(70f);
            if (ImGui.DragInt("##tv", ref Program.togetherVal, 1f, 0, 99999, "%d"))
            { if (Program.togetherVal < 0) Program.togetherVal = 0; Program.config.TogetherFilterValue = Program.togetherVal; Program.SaveConfig(); }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(70f);
            if (ImGui.Combo("##tu", ref Program.togetherUnit, UIShared.TogetherUnits, UIShared.TogetherUnits.Length))
            { Program.config.TogetherFilterUnit = Program.togetherUnit; Program.SaveConfig(); }
            ImGui.SameLine();
            long tThreshMs = Program.togetherUnit switch
            {
                0 => Program.togetherVal * 60_000L,
                1 => Program.togetherVal * 3_600_000L,
                _ => Program.togetherVal * 86_400_000L
            };
            int tMatch = Program.friends.Count(f =>
                (!Program.hideFavs || !Program.favorites.Contains(f.Id)) && f.TimeSpentMs < tThreshMs);
            ImGui.TextColored(new Vector4(0.4f, 0.9f, 0.5f, 1f), $"({tMatch} match)");
        }

        // Score range on its own row (InputInt needs width or only +/- shows)
        bool scoreFilt = Program.config.ScoreFilterEnabled;
        if (ImGui.Checkbox("Score range", ref scoreFilt))
        { Program.config.ScoreFilterEnabled = scoreFilt; Program.SaveConfig(); }
        if (Program.config.ScoreFilterEnabled)
        {
            ImGui.SameLine();
            ImGui.TextDisabled("min");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(72f);
            int smin = Program.config.ScoreFilterMin;
            if (ImGui.DragInt("##smin", ref smin, 1f, 0, 100, "%d"))
            { Program.config.ScoreFilterMin = Math.Clamp(smin, 0, 100); Program.SaveConfig(); }
            ImGui.SameLine();
            ImGui.TextDisabled("max");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(72f);
            int smax = Program.config.ScoreFilterMax;
            if (ImGui.DragInt("##smax", ref smax, 1f, 0, 100, "%d"))
            { Program.config.ScoreFilterMax = Math.Clamp(smax, 0, 100); Program.SaveConfig(); }
            ImGui.SameLine();
            int lo = Math.Min(Program.config.ScoreFilterMin, Program.config.ScoreFilterMax);
            int hi = Math.Max(Program.config.ScoreFilterMin, Program.config.ScoreFilterMax);
            int sMatch = Program.friends.Count(f =>
            {
                if (Program.hideFavs && Program.favorites.Contains(f.Id)) return false;
                int s = FriendsManager.CalculateFriendScore(f, Program.favorites);
                return s >= lo && s <= hi;
            });
            ImGui.TextColored(new Vector4(0.4f, 0.9f, 0.5f, 1f), $"({sMatch} match)");
        }


        // Debounced search
        if (string.IsNullOrEmpty(_friendsSearchLive) && !string.IsNullOrEmpty(Program.searchText))
            _friendsSearchLive = Program.searchText;

        ImGui.Spacing();
        ImGui.SetNextItemWidth(100f);
        ImGui.Combo("##sf", ref Program.searchField, UIShared.SearchFields, UIShared.SearchFields.Length);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(sw * 0.45f);
        ImGui.InputText("Search##sq", ref _friendsSearchLive, 128);
        if (!string.IsNullOrEmpty(_friendsSearchLive))
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("x##clr"))
            {
                _friendsSearchLive = "";
                _friendsSearchApplied = "";
                Program.searchText = "";
                _friendsSearchCd = 0;
            }
        }

        if (_friendsSearchLive != _friendsSearchApplied)
        {
            _friendsSearchCd += ImGui.GetIO().DeltaTime;
            if (_friendsSearchCd > 0.15f)
            {
                _friendsSearchApplied = _friendsSearchLive;
                Program.searchText = _friendsSearchApplied;
                _friendsSearchCd = 0;
            }
        }
        else
            _friendsSearchCd = 0;

        if (Program.favByGroup.Any(kv => kv.Value.Count > 0 || Program.favGroupNames.ContainsKey(kv.Key)))
        {
            ImGui.Spacing();
            ImGui.TextDisabled("Exclude groups:");
            ImGui.SameLine();
            foreach (var tag in Program.favByGroup.Keys.OrderBy(t => t))
            {
                bool excl = Program.config.ExcludedFavGroups.Contains(tag);
                string lbl = Program.favGroupNames.TryGetValue(tag, out var gn) ? gn : tag;
                int cnt = Program.favByGroup[tag].Count;
                if (ImGui.Checkbox($"##{tag}_excl", ref excl))
                {
                    if (excl) { if (!Program.config.ExcludedFavGroups.Contains(tag)) Program.config.ExcludedFavGroups.Add(tag); }
                    else Program.config.ExcludedFavGroups.Remove(tag);
                    Program.SaveConfig();
                }
                ImGui.SameLine();
                ImGui.Text($"{lbl.Replace("&", "&&")} ({cnt})");
                ImGui.SameLine(0, 14);
            }
            ImGui.NewLine();
        }

        ImGui.Spacing();
        ImGui.SetNextItemWidth(180f);
        if (ImGui.Combo("Sort", ref Program.sort, UIShared.Sorts, UIShared.Sorts.Length))
        { Program.config.SortOptionIndex = Program.sort; Program.SaveConfig(); }

        if (Program.working && !Program.isUnfriending)
        {
            var dl = ImGui.GetWindowDrawList();
            var p = ImGui.GetCursorScreenPos();
            float barW = 220f;
            uint trackU32 = ImGui.GetColorU32(new Vector4(0.14f, 0.13f, 0.20f, 1f));
            float fillW = barW * (0.5f + 0.5f * (float)Math.Sin(ImGui.GetTime() * 4)) * 0.4f;
            dl.AddRect(p + new Vector2(0, 4), p + new Vector2(barW, 8), trackU32, 4f, ImDrawFlags.RoundCornersAll, 1f);
            dl.AddRect(p + new Vector2(0, 4), p + new Vector2(fillW, 8), ImGui.GetColorU32(UITheme.Accent), 4f, ImDrawFlags.RoundCornersAll, 1f);
            dl.AddText(p + new Vector2(barW + 12, 0), ImGui.GetColorU32(UITheme.SubText), "Working...");
            ImGui.Dummy(new Vector2(0, 16));
        }

        var excludedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in Program.config.ExcludedFavGroups)
            if (Program.favByGroup.TryGetValue(tag, out var eids))
                foreach (var id in eids) excludedIds.Add(id);

        Program.shown.Clear();
        var temp = Program.friends.ToList();
        if (Program.hideFavs) temp = temp.Where(f => !Program.favorites.Contains(f.Id)).ToList();
        if (excludedIds.Count > 0) temp = temp.Where(f => !excludedIds.Contains(f.Id)).ToList();
        if (Program.inactiveOn && Program.inactiveVal > 0)
        {
            var cutoff = Program.inactiveUnit switch
            {
                0 => DateTime.UtcNow.AddDays(-Program.inactiveVal),
                1 => DateTime.UtcNow.AddMonths(-Program.inactiveVal),
                _ => DateTime.UtcNow.AddYears(-Program.inactiveVal)
            };
            temp = temp.Where(f => string.IsNullOrEmpty(f.LastLogin) ||
                !DateTime.TryParse(f.LastLogin, out var lastLogin) || lastLogin.ToUniversalTime() < cutoff).ToList();
        }
        if (Program.togetherOn && Program.togetherVal >= 0)
        {
            long thMs = Program.togetherUnit switch
            {
                0 => Program.togetherVal * 60_000L,
                1 => Program.togetherVal * 3_600_000L,
                _ => Program.togetherVal * 86_400_000L
            };
            temp = temp.Where(f => f.TimeSpentMs < thMs).ToList();
        }

        if (Program.config.ScoreFilterEnabled)
        {
            int lo = Math.Min(Program.config.ScoreFilterMin, Program.config.ScoreFilterMax);
            int hi = Math.Max(Program.config.ScoreFilterMin, Program.config.ScoreFilterMax);
            temp = temp.Where(f =>
            {
                int s = FriendsManager.CalculateFriendScore(f, Program.favorites);
                return s >= lo && s <= hi;
            }).ToList();
        }
        if (!string.IsNullOrWhiteSpace(Program.searchText))
        {
            var q = Program.searchText.Trim().ToLowerInvariant();
            if (Program.searchField == 1)
            {
                temp = temp.Where(f =>
                {
                    foreach (var (tag, ids) in Program.favByGroup)
                        if (ids.Contains(f.Id))
                        {
                            var gn2 = Program.favGroupNames.TryGetValue(tag, out var g) ? g : tag;
                            if (gn2.ToLowerInvariant().Contains(q)) return true;
                        }
                    return false;
                }).ToList();
            }
            else temp = temp.Where(f => f.DisplayName.ToLowerInvariant().Contains(q)).ToList();
        }

        temp = Program.sort switch
        {
            0 => temp.OrderBy(f => string.IsNullOrEmpty(f.LastLogin) || !DateTime.TryParse(f.LastLogin, out var lastLogin) ? DateTime.MinValue : lastLogin.ToUniversalTime()).ToList(),
            1 => temp.OrderByDescending(f => string.IsNullOrEmpty(f.LastLogin) || !DateTime.TryParse(f.LastLogin, out var lastLogin) ? DateTime.MinValue : lastLogin.ToUniversalTime()).ToList(),
            2 => temp.OrderBy(f => f.DisplayName).ToList(),
            3 => temp.OrderByDescending(f => f.DisplayName).ToList(),
            4 => temp.OrderByDescending(f => f.TimeSpentMs).ToList(),
            5 => temp.OrderBy(f => f.TimeSpentMs).ToList(),
            6 => temp.OrderBy(f => FriendsManager.CalculateFriendScore(f, Program.favorites)).ToList(),
            7 => temp.OrderByDescending(f => FriendsManager.CalculateFriendScore(f, Program.favorites)).ToList(),
            _ => temp.OrderBy(f => f.DisplayName).ToList()
        };
        Program.shown = temp;

        float bottomBarH = Program.isUnfriending ? 90f : 50f;
        float listH = sh - ImGui.GetCursorPosY() - bottomBarH - ImGui.GetStyle().WindowPadding.Y * 2 - 60;
        if (listH < 80) listH = 80;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UITheme.Card);
        ImGui.PushStyleColor(ImGuiCol.Border, UITheme.CardBorder);
        ImGui.BeginChild("##list", new Vector2(-1, listH), ImGuiChildFlags.Borders);

        // Column header — x offsets are RELATIVE to the list child's left edge,
        // shared with the row layout below.
        const float COL_NAME = 48f, COL_SCORE = 268f, COL_AGO = 332f, COL_TOGETHER = 412f, COL_GROUP = 500f;
        var hdrP = ImGui.GetCursorScreenPos();
        var hdrDl = ImGui.GetWindowDrawList();
        float baseX = hdrP.X + 4; // match the 4px left inset used by the row separators
        hdrDl.AddText(new Vector2(baseX + COL_NAME, hdrP.Y), ImGui.GetColorU32(UITheme.SubText), "Name");
        hdrDl.AddText(new Vector2(baseX + COL_SCORE, hdrP.Y), ImGui.GetColorU32(UITheme.SubText), "Score");
        hdrDl.AddText(new Vector2(baseX + COL_AGO, hdrP.Y), ImGui.GetColorU32(UITheme.SubText), "Last seen");
        hdrDl.AddText(new Vector2(baseX + COL_TOGETHER, hdrP.Y), ImGui.GetColorU32(UITheme.SubText), "Together");
        hdrDl.AddText(new Vector2(baseX + COL_GROUP, hdrP.Y), ImGui.GetColorU32(UITheme.SubText), "Group");
        var sepP = hdrP + new Vector2(0, ImGui.GetTextLineHeightWithSpacing() + 2);
        hdrDl.AddLine(sepP + new Vector2(4, 0), sepP + new Vector2(ImGui.GetContentRegionAvail().X, 0),
            ImGui.GetColorU32(UITheme.CardBorder), 1f);
        ImGui.Dummy(new Vector2(0, ImGui.GetTextLineHeightWithSpacing() + 2));

        const float IMG_SIZE = 32f;
        const float ROW_H = IMG_SIZE + 4f;

        for (int i = 0; i < Program.shown.Count; i++)
        {
            var f = Program.shown[i];
            var ago = string.IsNullOrEmpty(f.LastLogin) || !DateTime.TryParse(f.LastLogin, out var lastLogin)
                ? "never"
                : Program.Ago(lastLogin);
            var together = Program.FormatTimeSpent(f.TimeSpentMs);
            bool sel = Program.selected.Contains(i);
            int score = FriendsManager.CalculateFriendScore(f, Program.favorites);
            var scoreCol = score < 20 ? UITheme.Danger : score < 50 ? UITheme.Warning : UITheme.Success;

            string groupLabel = "";
            foreach (var (tag, ids) in Program.favByGroup.OrderBy(kv => kv.Key))
                if (ids.Contains(f.Id))
                { groupLabel = Program.favGroupNames.TryGetValue(tag, out var gn3) ? gn3 : tag; break; }

            ImGui.PushID(i);
            var rowStart = ImGui.GetCursorScreenPos();

            if (sel)
            {
                var dl = ImGui.GetWindowDrawList();
                dl.AddRectFilled(rowStart - new Vector2(4, 0), rowStart + new Vector2(ImGui.GetContentRegionAvail().X + 8, ROW_H),
                    ImGui.GetColorU32(new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.12f)));
            }

            if (ImGui.Selectable($"##s{i}", sel, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowOverlap, new Vector2(0, ROW_H)))
            {
                if (Raylib.IsKeyDown(KeyboardKey.LeftControl))
                    _ = sel ? Program.selected.Remove(i) : Program.selected.Add(i);
                else
                {
                    Program.selected.Clear();
                    Program.selected.Add(i);
                }
            }

            // AllowOverlap means the Selectable does NOT advance the cursor; the
            // Dummy below owns the row pitch. Without it every row stacks at the
            // same Y and the drawn avatars/text overlap.
            ImGui.Dummy(new Vector2(0, ROW_H));

            // Right-click context menu for this friend
            if (ImGui.BeginPopupContextItem("##friend_ctx"))
            {
                if (!Program.selected.Contains(i))
                {
                    Program.selected.Clear();
                    Program.selected.Add(i);
                }

                ImGui.TextDisabled(f.DisplayName ?? "");
                ImGui.Separator();

                if (ImGui.MenuItem("Open VRChat profile"))
                {
                    try
                    {
                        var url = "https://vrchat.com/home/user/" + f.Id;
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
                    }
                    catch { }
                }
                if (ImGui.MenuItem("Copy user ID"))
                    ImGui.SetClipboardText(f.Id ?? "");
                if (ImGui.MenuItem("Copy display name"))
                    ImGui.SetClipboardText(f.DisplayName ?? "");

                ImGui.Separator();

                bool isFav = Program.favorites.Contains(f.Id);
                if (isFav)
                {
                    if (ImGui.MenuItem("Unfavorite"))
                    {
                        var uid = f.Id; var name = f.DisplayName;
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await Program.api.RemoveFriendFavoriteAsync(uid);
                                Program.favorites.Remove(uid);
                                foreach (var set in Program.favByGroup.Values) set.Remove(uid);
                                Program.ShowToast("Unfavorite", name);
                                Program.status = "Unfavorited " + name;
                            }
                            catch (Exception ex) { Program.ShowToast("Unfavorite failed", ex.Message); }
                        });
                    }
                    if (ImGui.BeginMenu("Move to group"))
                    {
                        for (int g = 0; g < 4; g++)
                        {
                            string tag = "group_" + g;
                            string label = Program.favGroupNames.TryGetValue(tag, out var gn) ? gn + " (" + tag + ")" : tag;
                            label = new string(label.Select(c => c >= 32 && c <= 126 ? c : '?').ToArray());
                            if (ImGui.MenuItem(label + "##mv" + g))
                            {
                                var uid = f.Id; var name = f.DisplayName; var t = tag;
                                _ = Task.Run(async () =>
                                {
                                    try
                                    {
                                        await Program.api.RemoveFriendFavoriteAsync(uid);
                                        await Program.api.AddFriendFavoriteAsync(uid, t);
                                        Program.favorites.Add(uid);
                                        foreach (var set in Program.favByGroup.Values) set.Remove(uid);
                                        if (!Program.favByGroup.ContainsKey(t))
                                            Program.favByGroup[t] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                        Program.favByGroup[t].Add(uid);
                                        Program.ShowToast("Moved", name + " -> " + t);
                                    }
                                    catch (Exception ex) { Program.ShowToast("Move failed", ex.Message); }
                                });
                            }
                        }
                        ImGui.EndMenu();
                    }
                }
                else
                {
                    if (ImGui.BeginMenu("Add to group"))
                    {
                        for (int g = 0; g < 4; g++)
                        {
                            string tag = "group_" + g;
                            string label = Program.favGroupNames.TryGetValue(tag, out var gn) ? gn + " (" + tag + ")" : tag;
                            label = new string(label.Select(c => c >= 32 && c <= 126 ? c : '?').ToArray());
                            if (ImGui.MenuItem(label + "##add" + g))
                            {
                                var uid = f.Id; var name = f.DisplayName; var t = tag;
                                _ = Task.Run(async () =>
                                {
                                    try
                                    {
                                        await Program.api.AddFriendFavoriteAsync(uid, t);
                                        Program.favorites.Add(uid);
                                        if (!Program.favByGroup.ContainsKey(t))
                                            Program.favByGroup[t] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                        Program.favByGroup[t].Add(uid);
                                        Program.ShowToast("Favorited", name + " -> " + t);
                                    }
                                    catch (Exception ex) { Program.ShowToast("Favorite failed", ex.Message); }
                                });
                            }
                        }
                        ImGui.EndMenu();
                    }
                }

                ImGui.Separator();
                if (ImGui.MenuItem("Unfriend"))
                {
                    Program.selected.Clear();
                    Program.selected.Add(i);
                    _openUnfriendConfirm = true;
                }
                ImGui.EndPopup();
            }

            // Row content: avatar + aligned columns. Widget-based text (the proven
            // original approach) so names always render and rows auto-size.
            ImGui.SetCursorScreenPos(rowStart);
            var tex = TextureCache.RequestTexture(f.ThumbnailUrl);
            if (tex.HasValue && tex.Value.Id != 0)
                ImGui.Image((nint)tex.Value.Id, new Vector2(IMG_SIZE, IMG_SIZE));
            else
            {
                var dl = ImGui.GetWindowDrawList();
                var avatarP = rowStart + new Vector2(4, 4);
                dl.AddRectFilled(avatarP, avatarP + new Vector2(IMG_SIZE - 8, IMG_SIZE - 8),
                    ImGui.GetColorU32(new Vector4(0.2f, 0.2f, 0.3f, 1f)), 6f);
                dl.AddText(avatarP + new Vector2((IMG_SIZE - 16) * 0.4f, (IMG_SIZE - 16) * 0.2f),
                    ImGui.GetColorU32(new Vector4(0.5f, 0.5f, 0.6f, 1f)), "?");
                ImGui.Dummy(new Vector2(IMG_SIZE, IMG_SIZE));
            }

            float textY = rowStart.Y + (ROW_H - ImGui.GetTextLineHeight()) * 0.5f;
            var rowDl = ImGui.GetWindowDrawList();
            float bx = rowStart.X;

            rowDl.AddText(new Vector2(bx + COL_NAME, textY), ImGui.GetColorU32(UITheme.Text),
                f.DisplayName.Length > 32 ? f.DisplayName.Substring(0, 29) + "..." : f.DisplayName);
            rowDl.AddText(new Vector2(bx + COL_SCORE, textY), ImGui.GetColorU32(scoreCol), score.ToString());
            rowDl.AddText(new Vector2(bx + COL_AGO, textY), ImGui.GetColorU32(UITheme.SubText), ago);
            rowDl.AddText(new Vector2(bx + COL_TOGETHER, textY), ImGui.GetColorU32(UITheme.SubText), together);
            rowDl.AddText(new Vector2(bx + COL_GROUP, textY),
                string.IsNullOrEmpty(groupLabel) ? ImGui.GetColorU32(UITheme.SubText) : ImGui.GetColorU32(UITheme.Accent),
                string.IsNullOrEmpty(groupLabel) ? "-" : groupLabel);

            if (sel)
                rowDl.AddRect(rowStart - new Vector2(4, 2), rowStart + new Vector2(ImGui.GetContentRegionAvail().X + 4, ROW_H + 2),
                    ImGui.GetColorU32(new Vector4(UITheme.Accent.X, UITheme.Accent.Y, UITheme.Accent.Z, 0.4f)), 0f, ImDrawFlags.RoundCornersAll, 1f);

            ImGui.PopID();

            // subtle row separator
            if (i < Program.shown.Count - 1)
            {
                var rp = ImGui.GetCursorScreenPos();
                rowDl.AddLine(rp + new Vector2(4, 0), rp + new Vector2(ImGui.GetContentRegionAvail().X, 0),
                    ImGui.GetColorU32(new Vector4(0.16f, 0.15f, 0.24f, 0.5f)), 1f);
            }
        }

        ImGui.EndChild();
        ImGui.PopStyleColor(2);

        // -- Notes editor (when exactly 1 selected) ---------------------------
        if (Program.selected.Count == 1)
        {
            int idx = Program.selected.First();
            if (idx < Program.shown.Count)
            {
                var sf = Program.shown[idx];
                if (_lastNoteUserId != sf.Id)
                {
                    _lastNoteUserId = sf.Id;
                    _noteBuffer = FriendsManager.GetNote(sf.Id) ?? "";
                }
                ImGui.Spacing();
                ImGui.SetNextItemWidth(sw * 0.6f);
                if (ImGui.InputText($"Notes for {sf.DisplayName}##note", ref _noteBuffer, 256))
                {
                    FriendsManager.SetNote(sf.Id, _noteBuffer);
                }
            }
        }
        else
        {
            _lastNoteUserId = "";
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0, 4));
        if (UIWidgets.Button("Mark All", new Vector2(90, 28), new Vector4(0.2f, 0.19f, 0.28f, 0.8f)))
        { for (int i = 0; i < Program.shown.Count; i++) Program.selected.Add(i); }
        ImGui.SameLine();
        if (UIWidgets.Button("Unmark All", new Vector2(90, 28), new Vector4(0.2f, 0.19f, 0.28f, 0.8f)))
            Program.selected.Clear();
        ImGui.SameLine(0, 12);

        if (UIWidgets.Button("Backup JSON", new Vector2(100, 28), new Vector4(0.2f, 0.19f, 0.28f, 0.8f)))
            File.WriteAllText($"backup_{DateTime.Now:yyyyMMdd_HHmmss}.json", JsonSerializer.Serialize(Program.shown, new JsonSerializerOptions { WriteIndented = true }));

        ImGui.SameLine(0, 12);
        if (UIWidgets.Button("Bulk Select", new Vector2(100, 28), new Vector4(0.2f, 0.19f, 0.28f, 0.8f)))
            ImGui.OpenPopup("##bulk_menu");
        if (ImGui.BeginPopup("##bulk_menu"))
        {
            var inCutoff = Program.inactiveUnit switch
            {
                0 => DateTime.UtcNow.AddDays(-Program.inactiveVal),
                1 => DateTime.UtcNow.AddMonths(-Program.inactiveVal),
                _ => DateTime.UtcNow.AddYears(-Program.inactiveVal)
            };
            long tThreshMs = Program.togetherUnit switch
            {
                0 => Program.togetherVal * 60_000L,
                1 => Program.togetherVal * 3_600_000L,
                _ => Program.togetherVal * 86_400_000L
            };

            if (ImGui.MenuItem("Select All Inactive"))
                FriendsManager.SelectAllInactive(Program.shown, Program.selected, inCutoff);
            if (ImGui.MenuItem("Select All Low Time"))
                FriendsManager.SelectAllLowTime(Program.shown, Program.selected, tThreshMs);
            if (ImGui.MenuItem("Select Non-Favorites"))
                FriendsManager.SelectNonFavorites(Program.shown, Program.selected, Program.favorites);
            ImGui.SetNextItemWidth(80);
            int bMax = Program.config.ScoreBulkMax;
            if (ImGui.DragInt("Max##bulkScore", ref bMax, 1f, 0, 100, "%d"))
            { Program.config.ScoreBulkMax = Math.Clamp(bMax, 0, 100); Program.SaveConfig(); }
            if (ImGui.MenuItem("Select score 0 to max"))
                FriendsManager.SelectScoreRange(Program.shown, Program.selected, Program.favorites, 0, Program.config.ScoreBulkMax);
            if (ImGui.MenuItem("Select Low Score (<=25)"))
                    FriendsManager.SelectLowScore(Program.shown, Program.selected, Program.favorites, 25);
            if (ImGui.MenuItem("Invert Selection"))
                FriendsManager.InvertSelection(Program.shown, Program.selected);
            ImGui.EndPopup();
        }

        ImGui.SameLine();
        string btnLabel = Program.isUnfriending ? (Program.isPaused ? "Resume" : "Pause") : $"Unfriend ({Program.selected.Count})";
        bool canUnfriend = Program.selected.Count > 0 || Program.isUnfriending;
        if (!canUnfriend) ImGui.BeginDisabled();
        if (UIWidgets.DangerButton(btnLabel, new Vector2(Math.Max(120f, ImGui.CalcTextSize(btnLabel).X + 36), 28)))
        {
            if (Program.isUnfriending) Program.isPaused = !Program.isPaused;
            else if (Program.selected.Count > 0) ImGui.OpenPopup("##confirm_unfriend");
        }
        if (!canUnfriend) ImGui.EndDisabled();

        // Context menu can't open a modal while still active — defer to next frame
        if (_openUnfriendConfirm)
        {
            _openUnfriendConfirm = false;
            ImGui.OpenPopup("##confirm_unfriend");
        }

        if (ImGui.BeginPopupModal("##confirm_unfriend", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextColored(UITheme.Danger, $"Permanently unfriend {Program.selected.Count} user(s)?");
            ImGui.Spacing();
            if (UIWidgets.DangerButton("Yes, do it", new Vector2(120, 30)))
            {
                _ = Task.Run(Program.StartUnfriendProcess);
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (UIWidgets.Button("Cancel", new Vector2(80, 30), new Vector4(0.2f, 0.19f, 0.28f, 1f)))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }
}