using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Utils;
using TF.EX.Common.Extensions;
using TF.EX.Common.Interop;
using TF.EX.Domain;
using TF.EX.Domain.CustomComponent;
using TF.EX.Domain.Extensions;
using TF.EX.Domain.Interop;
using TF.EX.Domain.Models;
using TF.EX.Domain.Models.WebSocket;
using TF.EX.Domain.Ports;
using TF.EX.Domain.Services;
using TF.EX.Domain.Utils;
using TF.EX.Patchs.Entity.MenuItem;
using TowerFall;

namespace TF.EX.Patchs.Scene
{
    [HarmonyPatch(typeof(MainMenu))]
    public class MainMenuPatch
    {
        private class EditLobbyGuideEntity : Monocle.Entity
        {
            public EditLobbyGuideEntity() : base(-1)
            {
            }

            public override void Update()
            {
                base.Update();

                Visible = IsHostSeatUnjoined();
            }
        }

        private const float BANNER_Y = 185f;
        private const float CHANGELOG_X = 310f;
        private const float CHANGELOG_Y = 20f;
        private const float SUPPORT_X = 10f;
        private const float SUPPORT_Y = 20f;
        private const float NETPLAY_X = 220f;
        private const float NETPLAY_Y = 140f;
        private const float COOP_X = 290f;
        private const float COOP_Y = 180f;
        private const float VANILLA_BOTTOM_ROW_Y = 210f;
        private const float BOTTOM_ROW_SHIFT = 10f;

        private const string QUICKPLAY_BANNER_TITLE = "QUICK PLAY";
        private static readonly string[] QUICKPLAY_BANNER_LINES = { "JUMP INTO A RANDOM MATCH.", "CLOSEST OPPONENTS FIRST." };
        private const string LOBBIES_BANNER_TITLE = "LOBBIES";
        private static readonly string[] LOBBIES_BANNER_LINES = { "BROWSE PUBLIC LOBBIES", "OR CREATE YOUR OWN." };
        private const string PRIVATE_BANNER_TITLE = "PRIVATE";
        private static readonly string[] PRIVATE_BANNER_LINES = { "LOCKED LOBBY, JOINABLE", "ONLY WITH A CODE." };
        private const string PRIVATE_CREATE_BANNER_TITLE = "CREATE";
        private static readonly string[] PRIVATE_CREATE_BANNER_LINES = { "HOST A PRIVATE LOBBY AND", "SHARE ITS CODE WITH FRIENDS." };
        private const string PRIVATE_JOIN_BANNER_TITLE = "JOIN";
        private static readonly string[] PRIVATE_JOIN_BANNER_LINES = { "ENTER A CODE TO JOIN", "A FRIEND'S PRIVATE LOBBY." };
        private const string RANKED_BANNER_TITLE = "RANKED";
        private static readonly string[] RANKED_BANNER_LINES = { "1V1 BEST OF 3 SERIES", "CLIMB TO THE TOP!" };
        private const string RANKED_QUEUE_BANNER_TITLE = "QUEUE";
        private static readonly string[] RANKED_QUEUE_BANNER_LINES = { "FIND AN OPPONENT CLOSE", "TO YOUR RANKING." };
        private const string LEADERBOARD_BANNER_TITLE = "LEADERBOARD";
        private static readonly string[] LEADERBOARD_BANNER_LINES = { "TOP ARCHERS", "AND YOUR OWN RANK." };
        private const string SUPPORT_BANNER_TITLE = "SUPPORT EX";
        private static readonly string[] SUPPORT_BANNER_LINES = { "EX IS FREE! IF YOU ENJOY IT,", "HELP MAINTAIN IT ON PATREON." };
        private const string SUPPORT_URL = "https://patreon.com/DShadModdingAdventure";

        private static bool displayedWarning = false;


        private static List<LobbyInfos> lobbies = [];
        private static LobbyPanel lobbyPanel = null;
        private static Monocle.Entity spectateEntityButton = null;
        private static Monocle.Entity createEntityButton = null;
        private static Monocle.Entity copyCodeGuideEntity = null;
        internal static bool IsCopyCodeGuideVisible => copyCodeGuideEntity != null;
        private static Monocle.Entity editLobbyGuideEntity = null;

        private static LobbyVersusModeButton lobbyVersusModeButton = null;
        private static LobbyVersusCoinButton lobbyVersusCoinButton = null;
        private static LobbyVersusMapButton lobbyVersusMapButton = null;
        private static LobbyVersusPlayerCountButton lobbyVersusPlayerCountButton = null;
        private static LobbyVersusSeriesButton lobbyVersusSeriesButton = null;
        private static LobbyHostRoleButton lobbyHostRoleButton = null;
        private static SeriesScreen seriesScreen = null;
        private static RankedMatchCard rankedCard;
        private static bool wasOnNetplayScreen;
        private static MainMenu.MenuState changelogNextState = MainMenu.MenuState.Main;
        private static LobbyVarianText lobbyVarianText = null;
        private static List<VariantItem> variants = [];
        private static float variantsMaxY;

        private static DateTime nextServerPull = DateTime.UtcNow;
        private static DateTime nextJoinCodeAttempt = DateTime.UtcNow;

        private static Text noMsg;

        private static int? profileRank;

        [HarmonyPrefix]
        [HarmonyPatch("CallStateFunc")]
        public static bool MainMenu_CallStateFunc(MainMenu __instance, string name, MainMenu.MenuState state)
        {
            if (name == "Create" && __instance.OldState != MainMenu.MenuState.None)
            {
                RemoveStaleMenuItems(__instance, state);
            }

            switch (state.ToDomainModel())
            {
                case Domain.Models.MenuState.LobbyBrowser:
                    HandleLobbyBrowser(__instance, name);
                    return false;
                case Domain.Models.MenuState.LobbyBuilder:
                    HandleLobbyBuilder(__instance, name);
                    return false;
                case Domain.Models.MenuState.NetplaySelect:
                    if (name == "Create")
                    {
                        CreateNetplaySelect(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.PrivateSelect:
                    if (name == "Create")
                    {
                        CreatePrivateSelect(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.PrivateJoinCode:
                    if (name == "Create")
                    {
                        CreatePrivateJoinCode(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.QuickPlaySearch:
                    HandleQuickPlaySearch(__instance, name);
                    return false;
                case Domain.Models.MenuState.SeriesLobby:
                    HandleSeriesLobby(__instance, name);
                    return false;
                case Domain.Models.MenuState.Changelog:
                    HandleChangelog(__instance, name);
                    return false;
                case Domain.Models.MenuState.Tutorial:
                    HandleTutorial(__instance, name);
                    return false;
                case Domain.Models.MenuState.ChangelogHistory:
                    if (name == "Create")
                    {
                        CreateChangelogHistory(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.RankedSelect:
                    if (name == "Create")
                    {
                        CreateRankedSelect(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.Leaderboard:
                    if (name == "Create")
                    {
                        CreateLeaderboard(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.PlayerProfile:
                    if (name == "Create")
                    {
                        CreatePlayerProfile(__instance);
                    }
                    return false;
                case Domain.Models.MenuState.RankedSearch:
                    HandleRankedSearch(__instance, name);
                    return false;
                case Domain.Models.MenuState.Main:
                    if (name == "Create")
                    {
                        DropServerConnectionIfAny();
                    }
                    return true;
                case MenuState.PressStart:
                    if (!displayedWarning)
                    {
                        //bool hasUnsafeMod = false;
                        //var context = ServiceCollections.ResolveContext();

                        ////TODO: Check if we can use FortRise to get the modules
                        //var otherMods = context.Interop.LoadedMods.Where(module => module.Metadata.Name != "dshad.tf.ex" && module.Metadata.Name != "com.fortrise.adventure");

                        //foreach (var mod in otherMods)
                        //{
                        //    if (!_apiManager.IsModuleSafe(mod.ID))
                        //    {
                        //        hasUnsafeMod = true;
                        //        break;
                        //    }
                        //}

                        //if (hasUnsafeMod)
                        //{
                        //    Sounds.ui_clickSpecial.Play(160, 4);
                        //    Notification.Create(TFGame.Instance.Scene, "You have mods that might break with TF.EX! Expect bugs!", 10, 600);
                        //    hasShowedWarning = true;
                        //}
                    }

                    return true;
                default:
                    return true;
            }
        }

        private static void RemoveStaleMenuItems(MainMenu self, MainMenu.MenuState state)
        {
            foreach (var item in self.Layers[-1].GetList<TowerFall.MenuItem>())
            {
                if (item.CreatedState == state)
                {
                    self.Remove(item);
                }
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(MainMenu.State), MethodType.Setter)]
        public static void MainMenu_set_State(MainMenu __instance, ref MainMenu.MenuState value)
        {
            if (__instance.State != MainMenu.MenuState.PressStart || value != MainMenu.MenuState.Main)
            {
                return;
            }

            if (Tutorial.IsPending)
            {
                value = Domain.Models.MenuState.Tutorial.ToTFModel();
            }
        }

        private static MainMenu.MenuState WithPendingChangelog(MainMenu.MenuState next)
        {
            if (!Changelog.HasPending)
            {
                return next;
            }

            changelogNextState = next;
            return Domain.Models.MenuState.Changelog.ToTFModel();
        }

        private static void HandleChangelog(MainMenu self, string name)
        {
            if (name == "Create")
            {
                var next = changelogNextState;
                self.BackState = next;

                var panel = new ChangelogPanel(Changelog.Pending, "WHAT'S NEW IN EX", () => self.State = next);
                self.Add(panel);
                self.ToStartSelected = panel;

                self.ButtonGuideA.SetDetails(MenuButtonGuide.ButtonModes.Confirm, "CONTINUE");

                DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
                return;
            }

            if (name == "Destroy")
            {
                Changelog.MarkSeen();
                self.Add(new Saver(menu: true));
            }
        }

        private static void HandleTutorial(MainMenu self, string name)
        {
            if (name == "Create")
            {
                self.BackState = MainMenu.MenuState.Main;

                var panel = new TutorialPanel(Tutorial.Slides, () => self.State = MainMenu.MenuState.Main);
                self.Add(panel);
                self.ToStartSelected = panel;

                self.ButtonGuideA.SetDetails(MenuButtonGuide.ButtonModes.Confirm, "NEXT");
                self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "SKIP");
                return;
            }

            if (name == "Destroy")
            {
                Tutorial.MarkSeen();
                self.Add(new Saver(menu: true));
            }
        }

        private static void CreateChangelogHistory(MainMenu self)
        {
            var netplaySelect = Domain.Models.MenuState.NetplaySelect.ToTFModel();
            self.BackState = netplaySelect;

            var panel = new ChangelogPanel(Changelog.Releases, "EX CHANGELOG", () => self.State = netplaySelect);
            self.Add(panel);
            self.ToStartSelected = panel;

            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "BACK");

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        [HarmonyPostfix]
        [HarmonyPatch("CreateMain")]
        public static void MainMenu_CreateMain(MainMenu __instance)
        {
            ServiceCollections.ResolveInputService().ClearGuestInputs();
            WiderSetMenu.IsNetplayRequested = false;

            AddNetplayButtonToMenu(__instance);

            var mode = TowerFall.MainMenu.VersusMatchSettings?.Mode;
            var lobby = ServiceCollections.ResolveMatchmakingService().GetOwnLobby();
            if ((mode != null && mode.Value.IsNetplay()) || !lobby.IsEmpty)
            {
                var widerSetModApi = ServiceCollections.ResolveWiderSetModApi();
                if (widerSetModApi != null && widerSetModApi.IsWide)
                {
                    widerSetModApi.IsWide = false;
                }
            }

            var netplayManager = ServiceCollections.ResolveNetplayManager();
            var wasNetplay = TowerFall.MainMenu.VersusMatchSettings?.Mode.IsNetplay() == true || netplayManager.HasSetMode();

            TowerFall.MainMenu.VersusMatchSettings.ClearNetplayMode();
            NetplayOptions.Restore();

            if (netplayManager.HasSetMode())
            {
                netplayManager.ResetMode();
            }

            if (wasNetplay)
            {
                TFGameExtensions.ResetVersusChoices();
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(MethodType.Constructor, [typeof(MainMenu.MenuState)])]
        public static void MainMenu_ctor()
        {
            TowerFall.TFGame.ConsoleEnabled = true;
        }

        [HarmonyPostfix]
        [HarmonyPatch("Render")]
        public static void MainMenu_Render(MainMenu __instance)
        {
            Monocle.Draw.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, __instance.UILayer.Camera.Matrix);

            if (__instance.State == MainMenu.MenuState.Rollcall
                && TowerFall.MainMenu.VersusMatchSettings?.Mode.IsNetplay() == true)
            {
                var matchmakingService = ServiceCollections.ResolveMatchmakingService();

                var localPeerId = matchmakingService.GetRoomPeerId();
                var lobbyPlayers = matchmakingService.GetOwnLobby().Players.ToArray();
                var localSeat = matchmakingService.GetLocalSeat();

                foreach (var rollcallElement in __instance.GetAll<RollcallElement>())
                {
                    var seat = DynamicData.For(rollcallElement).Get<int>("playerIndex");

                    var seated = lobbyPlayers.FirstOrDefault(player => player.Seat == seat);

                    if (seated == null)
                    {
                        continue;
                    }

                    var isShown = matchmakingService.IsSpectator()
                        ? seated.IsHost
                        : seat != localSeat && seated.RoomPeerId != localPeerId && !seated.IsGuest;

                    if (!isShown)
                    {
                        continue;
                    }

                    var latency = matchmakingService.GetPingTo(seated);
                    var label = latency is int ms ? $"{ms} MS" : "... MS";
                    var color = matchmakingService.GetConnectionQualityTo(seated)?.ToColor() ?? Color.LightGray;
                    var pingAt = RollcallLayout.PingAt(rollcallElement);

                    Monocle.Draw.OutlineTextCentered(TFGame.Font, label, pingAt, color, Color.Black);

                    if (matchmakingService.IsRelayedWith(seated) is bool isRelayed)
                    {
                        var iconLeft = pingAt.X - TFGame.Font.MeasureString(label).X / 2f - ConnectionIcon.Size - 3f;
                        ConnectionIcon.Render(new Vector2(MathF.Floor(iconLeft), MathF.Floor(pingAt.Y - ConnectionIcon.Size / 2f)), isRelayed, color);
                    }
                }

                RenderWaitingForHost(matchmakingService);
                RenderCheckingConnections(matchmakingService);
                RenderQuickPlayStarting(matchmakingService);
                InputDelayAdvisor.Render();
            }
            else if (__instance.State.ToDomainModel() == Domain.Models.MenuState.SeriesLobby)
            {
                InputDelayAdvisor.Render();
            }

            if (__instance.State.ToDomainModel() is Domain.Models.MenuState.QuickPlaySearch or Domain.Models.MenuState.RankedSearch)
            {
                RenderSearchingCounts(ServiceCollections.ResolveMatchmakingService());
            }

            Monocle.Draw.SpriteBatch.End();

            Notification.RenderOnTop(__instance);
        }

        private static void RenderSearchingCounts(IMatchmakingService matchmakingService)
        {
            var searching = matchmakingService.GetSearchingCount();

            if (searching > 0)
            {
                var label = searching == 1 ? "1 PLAYER SEARCHING" : $"{searching} PLAYERS SEARCHING";
                Monocle.Draw.OutlineTextCentered(TFGame.Font, label, new Vector2(160f, 160f), Color.White, Color.Black);
            }

            var (setName, setSearching) = matchmakingService.IsSearchWide()
                ? ("STANDARD SET", matchmakingService.GetStandardSearchingCount())
                : ("WIDER SET", matchmakingService.GetWideSearchingCount());

            if (setSearching > 0)
            {
                var label = $"{setName}: {setSearching} SEARCHING";
                Monocle.Draw.OutlineTextJustify(TFGame.Font, label, new Vector2(8f, 8f), Color.Gray, Color.Black, new Vector2(0f, 0f));
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("CallStateFunc")]
        public static void MainMenu_CallStateFunc_Postfix(MainMenu __instance, string name, MainMenu.MenuState state)
        {
            if (state == MainMenu.MenuState.Rollcall)
            {
                HandleCopyCodeGuide(__instance, name);
                HandleEditLobbyGuide(__instance, name);
            }
        }

        private static void HandleEditLobbyGuide(MainMenu self, string name)
        {
            if (editLobbyGuideEntity != null)
            {
                editLobbyGuideEntity.RemoveSelf();
                editLobbyGuideEntity = null;
            }

            if (name != "Create")
            {
                return;
            }

            editLobbyGuideEntity = new EditLobbyGuideEntity();
            var editLobbyGuide = new MenuButtonGuide(1);
            editLobbyGuide.SetDetails(MenuButtonGuide.ButtonModes.Start, "EDIT LOBBY");
            editLobbyGuideEntity.Add(editLobbyGuide);
            self.Add(editLobbyGuideEntity);
        }



        private static bool IsHostSeatUnjoined()
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (!matchmakingService.CanEditLobbySettings()
                || TFGame.Instance.Scene is not MainMenu menu
                || menu.State != MainMenu.MenuState.Rollcall)
            {
                return false;
            }

            var seat = matchmakingService.GetLocalSeat();
            var ownElement = menu.GetAll<RollcallElement>()
                .FirstOrDefault(rc => DynamicData.For(rc).Get<int>("playerIndex") == seat);

            return ownElement != null && DynamicData.For(ownElement).Get<Monocle.StateMachine>("state").State == 0;
        }

        public static bool TryOpenLobbyEditor(int seat)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (Domain.Context.LobbyBuilderContext.IsEditing
                || seat != matchmakingService.GetLocalSeat()
                || !matchmakingService.CanEditLobbySettings()
                || TFGame.Instance.Scene is not MainMenu menu
                || menu.State != MainMenu.MenuState.Rollcall)
            {
                return false;
            }

            Domain.Context.LobbyBuilderContext.BeginEdit(matchmakingService.GetOwnLobby());
            Sounds.ui_click.Play();
            menu.State = Domain.Models.MenuState.LobbyBuilder.ToTFModel();

            return true;
        }

        [HarmonyPrefix]
        [HarmonyPatch("CreateVersusOptions")]
        public static void MainMenu_CreateVersusOptions_Prefix()
        {
            var modes = FortRise.GameModeRegistry.VersusGameModes;

            if (FortRise.GameModeRegistry.ModesToVersusGameMode.TryGetValue(VersusModeExtensions.NetplayMode, out var netplay) && modes.Remove(netplay))
            {
                modes.Add(netplay);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("CreateVersusOptions")]
        public static void MainMenu_CreateVersusOptions(MainMenu __instance)
        {
            if (MainMenu.VersusMatchSettings.Mode == TowerFall.Modes.LastManStanding)
            {
                var button = TFGame.Instance.Scene.GetToBeSpawned<VersusModeButton>();
                __instance.ToStartSelected = button;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch("Update")]
        public static void MainMenu_Update_Postfix(MainMenu __instance)
        {
            var ownLobby = ServiceCollections.ResolveMatchmakingService().GetOwnLobby();
            if (!ownLobby.IsEmpty)
            {
                TowerFall.MainMenu.NoGamepadUpdates = true;
            }
            else if (TowerFall.MainMenu.VersusMatchSettings?.Mode.IsNetplay() == true)
            {
                TowerFall.MainMenu.NoGamepadUpdates = false;
            }

            var netplayManager = ServiceCollections.ResolveNetplayManager();
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var replayService = ServiceCollections.ResolveReplayService();
            var inputService = ServiceCollections.ResolveInputService();
            var logger = ServiceCollections.ResolveLogger();

            if (matchmakingService.GetOwnLobby().IsEmpty)
            {
                var state = __instance.State.ToDomainModel();
                var isNetplayEntry = state == Domain.Models.MenuState.NetplaySelect;

                if (!state.IsNetplayScreen())
                {
                    if (wasOnNetplayScreen)
                    {
                        MenuInput.UpdateInputs();
                        wasOnNetplayScreen = false;
                    }

                    inputService.ObserveLocalDevice(shouldCheckStartAndBack: true);
                }
                else
                {
                    wasOnNetplayScreen = true;

                    inputService.KeepOnlyLocalInputInMenus();

                    if (LocalPlayersPanel.CanJoin(__instance))
                    {
                        LocalPlayersPanel.UpdateGuests(inputService);
                    }

                    if (!inputService.HasUsableLocalInput())
                    {
                        inputService.ObserveLocalDevice(shouldCheckStartAndBack: !isNetplayEntry);
                    }

                    inputService.KeepOnlyLocalInputInMenus();
                    LocalPlayersPanel.Ensure(__instance);
                }
            }
            else
            {
                matchmakingService.ReconcileRollcallIfPending();
                matchmakingService.ShowPendingSpectatorNoticeIfAny();

                if (__instance.State.ToDomainModel() == Domain.Models.MenuState.SeriesLobby && inputService.GetLocalPlayerCount() > 1)
                {
                    inputService.KeepOnlyLocalInputInMenus();
                }
            }

            if (__instance.State.ToDomainModel() == Domain.Models.MenuState.RankedSearch)
            {
                matchmakingService.ReportRankedPingIfDue();
            }

            InputDelayAdvisor.Update(__instance);

            if (__instance.State == MainMenu.MenuState.Rollcall && (InputDelayAdvisor.TapReleased || !InputDelayAdvisor.ConsumedAlt2 && Alt2Pressed()))
            {
                CopyPrivateCodeToClipboard(__instance, matchmakingService);
            }

            if (__instance.State.ToDomainModel() == Domain.Models.MenuState.LobbyBrowser)
            {
                if (MenuInput.Start)
                {
                    Domain.Context.LobbyBuilderContext.IsPrivate = false;
                    __instance.State = TF.EX.Domain.Models.MenuState.LobbyBuilder.ToTFModel();
                    return;
                }

                if (MenuInput.Alt && DateTime.UtcNow >= nextServerPull)
                {
                    inputService.DisableAllControllers();

                    nextServerPull = DateTime.UtcNow.AddSeconds(3);
                    Sounds.ui_altCostumeShift.Play();
                    __instance.AddLoader("FINDING LOBBIES...");

                    foreach (var lobby in lobbies.ToArray())
                    {
                        lobby.RemoveSelf();
                    }

                    lobbies.Clear();

                    if (lobbyPanel != null)
                    {
                        lobbyPanel.RemoveSelf();
                        lobbyPanel = null;
                    }

                    matchmakingService.ResetLobbies();
                    matchmakingService.GetLobbies(OnRetrieveSuccess, () =>
                    {
                        __instance.RemoveLoader();
                        Notification.Create(__instance, "Failed to retrieve lobbies...");
                        Sounds.ui_invalid.Play();
                        inputService.EnableAllControllers();
                    });
                    return;
                }

                if (MenuInput.Alt2)
                {
                    if (!lobbies.SingleOrDefault(lobby => lobby.Selected))
                    {
                        Notification.Create(__instance, "You must select a lobby to spectate!");
                        Sounds.ui_invalid.Play();
                        return;
                    }

                    var lobbyToSpectate = lobbies.Single(lobby => lobby.Selected).Lobby;
                    var (canSpectate, message) = (lobbyToSpectate.CanJoin, lobbyToSpectate.CanNotJoinReason);

                    if (!canSpectate)
                    {
                        logger.LogError<MainMenuPatch>($"Can't join lobby because of custom mod: {message}");

                        TowerFall.Sounds.ui_invalid.Play();
                        return;
                    }

                    if (string.IsNullOrEmpty(lobbyToSpectate.RoomId))
                    {
                        logger.LogError<MainMenuPatch>("Lobby to spectate is null?");

                        return;
                    }

                    inputService.DisableAllControllers();
                    __instance.AddLoader("JOINING LOBBY AS SPECTATOR");

                    matchmakingService.JoinLobby(lobbyToSpectate.RoomId, false, () => OnJoinSuccess(__instance, lobbyToSpectate, false), () => OnFailedToJoinLobby(__instance));
                }
            }

            if (__instance.State.ToDomainModel() == Domain.Models.MenuState.LobbyBuilder)
            {
                if (MenuInput.Start)
                {
                    LobbyVersusSeriesButton.EnforceSeriesRules(matchmakingService.GetOwnLobby());

                    var variantsToggle = variants
                        .Where(v => v is VariantToggle && (v as VariantToggle).Variant.Value)
                        .Select(v => (v as VariantToggle).Variant.Title)
                        .ToList();

                    if (Domain.Context.LobbyBuilderContext.IsEditing)
                    {
                        var editedLobby = matchmakingService.GetOwnLobby();

                        if (Domain.Context.LobbyBuilderContext.HasChanges(editedLobby, variantsToggle))
                        {
                            editedLobby.GameData.Variants = variantsToggle.ToArray();
                            CatalogLobbyMods(editedLobby, variantsToggle);
                            AddWiderSetLobbyMod(editedLobby);

                            var maxPlayers = editedLobby.MaxPlayers;
                            var gameData = editedLobby.GameData;
                            var mods = editedLobby.Mods.ToList();

                            Task.Run(() => matchmakingService.UpdateLobbySettings(maxPlayers, gameData, mods));
                        }

                        Domain.Context.LobbyBuilderContext.EndEdit();

                        Sounds.ui_click.Play();

                        __instance.State = MainMenu.MenuState.Rollcall;
                        __instance.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();
                        matchmakingService.RequestRollcallReconcile();

                        return;
                    }

                    var roomId = Guid.NewGuid().ToString();

                    var roomUrl = $"{NetplayPreferences.Server}/room/{roomId}";

                    var lobby = matchmakingService.GetOwnLobby();
                    lobby.GameData.Variants = variantsToggle.ToArray();
                    CatalogLobbyMods(lobby, variantsToggle);
                    lobby.Name = NetplayPreferences.Name;
                    lobby.RoomId = roomId;
                    lobby.Kind = (Domain.Context.LobbyBuilderContext.IsPrivate ? LobbyKind.Private : LobbyKind.Standard).ToString();
                    lobby.IsSpectatorHosted = Domain.Context.LobbyBuilderContext.IsPrivate && Domain.Context.LobbyBuilderContext.IsSpectatorHost;
                    lobby.Players.Add(new Domain.Models.WebSocket.Player
                    {
                        Name = NetplayPreferences.Name,
                        IsHost = true,
                        CustomVariants = MainMenu.VersusMatchSettings.Variants.CustomVariantTitles(),
                        UseInstantReplay = NetplayOptions.UseInstantReplay,
                        HaveModifiedGameFiles = GameFilesIntegrity.IsModified,
                        Platform = Domain.Utils.Platform.Current
                    });
                    AddWiderSetLobbyMod(lobby);

                    __instance.AddLoader("CREATING LOBBY...");
                    Sounds.ui_click.Play();

                    inputService.DisableAllControllers();

                    Action onSucess = () =>
                    {
                        inputService.EnableAllControllers();
                        inputService.DisableAllControllerExceptLocal();
                        __instance.RemoveLoader();
                        Sounds.ui_click.Play();
                        __instance.State = MainMenu.MenuState.Rollcall;
                        __instance.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();
                        var roomPeerUrl = $"{roomUrl}?peer={matchmakingService.GetRoomPeerId()}";

                        if (matchmakingService.IsSpectator())
                        {
                            netplayManager.SetSpectatorMode(roomPeerUrl, null);
                        }
                        else
                        {
                            netplayManager.SetRoomAndServerMode(roomPeerUrl, true);
                        }

                        StateApi.Current.SetSeed(matchmakingService.GetOwnLobby().GameData.Seed);

                        //Apply length
                        MainMenu.VersusMatchSettings.MatchLength = (MatchSettings.MatchLengths)lobby.GameData.MatchLength;

                        //if (MainMenu.VersusMatchSettings.Variants.ContainsCustomVariant(lobby.GameData.Variants))
                        //{
                        //    Sounds.ui_clickSpecial.Play(160, 4);
                        //    Notification.Create(__instance, $"Be CAREFUL! Custom variants might not work properly", 15, 500);
                        //}
                    };

                    Action onFail = () =>
                    {
                        Notification.Create(__instance, $"Failed to create lobby", 10, 120);
                        inputService.EnableAllControllers();
                        __instance.RemoveLoader();
                        TowerFall.Sounds.ui_invalid.Play();
                        __instance.State = Domain.Context.LobbyBuilderContext.IsPrivate
                            ? Domain.Models.MenuState.PrivateSelect.ToTFModel()
                            : Domain.Models.MenuState.LobbyBrowser.ToTFModel();
                    };

                    matchmakingService.CreateLobby(onSucess, onFail);
                }
            }
        }

        private static void AddNetplayButtonToMenu(MainMenu self)
        {
            try
            {
                var fight = self.GetToBeSpawned<FightButton>();
                var coop = self.GetToBeSpawned<CoOpButton>();
                var trials = self.GetToBeSpawned<TrialsButton>();
                var archives = self.GetToBeSpawned<ArchivesButton>();
                var workshop = self.GetToBeSpawned<WorkshopButton>();

                if (fight == null || coop == null)
                {
                    return;
                }

                self.RemoveToBeSpawned(coop);

                foreach (var button in self.GetAllToBeSpawned<MainModeButton>())
                {
                    if (Math.Abs(button.Position.Y - VANILLA_BOTTOM_ROW_Y) < 1f)
                    {
                        button.Position.Y += BOTTOM_ROW_SHIFT;
                        Traverse.Create(button).Field("tweenTo").SetValue(button.Position);
                    }
                }

                var netplay = new NetplayButton(new Vector2(NETPLAY_X, NETPLAY_Y), new Vector2(480f, 120f), () =>
                {
                    Engine.TFGamePatch.RequestNetplayEntry(self, () =>
                    {
                        WiderSetMenu.IsNetplayRequested = true;
                        self.State = WithPendingChangelog(WiderSetMenu.SelectionState ?? Domain.Models.MenuState.NetplaySelect.ToTFModel());
                    });
                })
                {
                    RefusalCheck = Engine.TFGamePatch.GetNetplayEntryRefusal
                };

                var compactCoOp = new CompactCoOpButton(new Vector2(COOP_X, COOP_Y), new Vector2(480f, COOP_Y));

                fight.RightItem = netplay;
                netplay.LeftItem = fight;
                netplay.RightItem = compactCoOp;
                compactCoOp.LeftItem = netplay;
                compactCoOp.UpItem = netplay;

                if (trials != null)
                {
                    trials.UpItem = fight;
                }

                if (archives != null)
                {
                    archives.UpItem = netplay;
                    netplay.DownItem = archives;
                }

                if (workshop != null)
                {
                    workshop.UpItem = compactCoOp;
                    compactCoOp.DownItem = workshop;
                }
                else if (archives != null)
                {
                    compactCoOp.DownItem = archives;
                }

                if (self.ToStartSelected is CoOpButton)
                {
                    self.ToStartSelected = compactCoOp;
                }

                self.Add(new TowerFall.MenuItem[] { netplay, compactCoOp });
            }
            catch (Exception ex)
            {
                var logger = ServiceCollections.ResolveLogger();
                logger.LogError<MainMenuPatch>("Error when adding the netplay button to the main menu", ex);
            }
        }

        private static void CreateNetplaySelect(MainMenu self)
        {
            if (!MainMenu.VersusMatchSettings.ApplyNetplayMode())
            {
                ServiceCollections.ResolveLogger().LogError<MainMenuPatch>("Netplay game mode is not registered", null);
            }

            MatchVariantsPatchs.DisableUnauthorized(MainMenu.VersusMatchSettings.Variants);

            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            matchmakingService.ResetLobby();
            matchmakingService.ResetPeer();
            ServiceCollections.ResolveInputService().EnableAllControllers();

            Domain.Context.MenuReturn.NetplayEntry = ResolveNetplayEntryState(self) ?? Domain.Context.MenuReturn.NetplayEntry;
            Domain.Context.LobbyBuilderContext.IsPrivate = false;
            self.BackState = Domain.Context.MenuReturn.NetplayEntry ?? MainMenu.MenuState.Main;

            var quickPlay = new NetplayMenuButton(new Vector2(55f, 90f), new Vector2(-160f, 120f), "QUICK PLAY", "2-4 ARCHERS", TFGame.MenuAtlas["GoldenArrow"], () =>
            {
                self.State = Domain.Models.MenuState.QuickPlaySearch.ToTFModel();
            })
            {
                TitleScale = 1f,
                RefusalCheck = () => ServiceCollections.ResolveInputService().GetLocalPlayerCount() > Domain.Models.Constants.MAX_LOCAL_PLAYERS ? $"QUICK PLAY IS {Domain.Models.Constants.MAX_LOCAL_PLAYERS} PLAYERS MAX PER DEVICE" : null
            };

            var ranked = new NetplayMenuButton(new Vector2(125f, 90f), new Vector2(125f, -80f), "RANKED", "1V1 SERIES", TFGame.MenuAtlas["teamA"], () =>
            {
                self.State = Domain.Models.MenuState.RankedSelect.ToTFModel();
            })
            {
                TitleScale = 1f,
                RefusalCheck = () => ServiceCollections.ResolveInputService().GetLocalPlayerCount() > 1 ? "RANKED IS ONE PLAYER PER DEVICE" : null
            };

            var lobbyList = new NetplayMenuButton(new Vector2(195f, 90f), new Vector2(195f, -80f), "LOBBIES", "BROWSE GAMES", TFGame.MenuAtlas["browseWorkshopButton"], () =>
            {
                self.State = Domain.Models.MenuState.LobbyBrowser.ToTFModel();
            })
            {
                TitleScale = 1f
            };

            var privateMatch = new NetplayMenuButton(new Vector2(265f, 90f), new Vector2(560f, 120f), "PRIVATE", "INVITE ONLY", TFGame.MenuAtlas["map/towerLock"], () =>
            {
                self.State = Domain.Models.MenuState.PrivateSelect.ToTFModel();
            })
            {
                TitleScale = 1f
            };

            quickPlay.RightItem = ranked;
            ranked.LeftItem = quickPlay;
            ranked.RightItem = lobbyList;
            lobbyList.LeftItem = ranked;
            lobbyList.RightItem = privateMatch;
            privateMatch.LeftItem = lobbyList;

            var support = new CornerButton(new Vector2(SUPPORT_X, SUPPORT_Y), new Vector2(SUPPORT_X - 120f, SUPPORT_Y), "SUPPORT", TFGame.Atlas["versus/teamRevive"], 2f, 0f, () => OpenSupportPage(self));

            var banner = BuildVersusSelectBanner();
            banner.Track(() => quickPlay.Selected, QUICKPLAY_BANNER_TITLE, QUICKPLAY_BANNER_LINES);
            banner.Track(() => ranked.Selected, RANKED_BANNER_TITLE, RANKED_BANNER_LINES);
            banner.Track(() => lobbyList.Selected, LOBBIES_BANNER_TITLE, LOBBIES_BANNER_LINES);
            banner.Track(() => privateMatch.Selected, PRIVATE_BANNER_TITLE, PRIVATE_BANNER_LINES);
            banner.Track(() => support.Selected, SUPPORT_BANNER_TITLE, SUPPORT_BANNER_LINES);

            self.Add(new TowerFall.MenuItem[] { quickPlay, ranked, lobbyList, privateMatch, support, banner });
            self.ToStartSelected = self.OldState.ToDomainModel() == Domain.Models.MenuState.RankedSelect ? ranked : quickPlay;

            if (Changelog.Releases.Count > 0)
            {
                var changelog = new CornerButton(new Vector2(CHANGELOG_X, CHANGELOG_Y), new Vector2(CHANGELOG_X + 120f, CHANGELOG_Y), "CHANGELOG", TFGame.MenuAtlas["awardBanner"], 1f, 1f, () =>
                {
                    self.State = Domain.Models.MenuState.ChangelogHistory.ToTFModel();
                });
                support.LinkItems(quickPlay, ranked);
                changelog.LinkItems(lobbyList, privateMatch);
                support.RightItem = changelog;
                changelog.LeftItem = support;
                self.Add(changelog);

                if (self.OldState.ToDomainModel() == Domain.Models.MenuState.ChangelogHistory)
                {
                    self.ToStartSelected = changelog;
                }
            }
            else
            {
                support.LinkItems(quickPlay, ranked, lobbyList, privateMatch);
            }

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void OpenSupportPage(MainMenu self)
        {
            try
            {
                UrlService.Open(SUPPORT_URL);
            }
            catch (Exception ex)
            {
                ServiceCollections.ResolveLogger().LogError<MainMenuPatch>("Failed to open the support page", ex);
                TowerFall.Sounds.ui_invalid.Play();
                Notification.Create(self, "PATREON.COM/DSHADMODDINGADVENTURE", 10, 600);
            }
        }

        private static void CreatePrivateSelect(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();

            if (self.OldState == MainMenu.MenuState.Rollcall)
            {
                var matchmakingService = ServiceCollections.ResolveMatchmakingService();
                matchmakingService.ResetLobby();
                matchmakingService.ResetPeer();
                ServiceCollections.ResolveInputService().EnableAllControllers();
            }

            var create = new NetplayMenuButton(new Vector2(100f, 90f), new Vector2(-160f, 120f), "CREATE", "HOST A LOBBY", TFGame.MenuAtlas["editorQuill"], () =>
            {
                Domain.Context.LobbyBuilderContext.IsPrivate = true;
                self.State = Domain.Models.MenuState.LobbyBuilder.ToTFModel();
            });

            var join = new NetplayMenuButton(new Vector2(220f, 90f), new Vector2(560f, 120f), "JOIN", "ENTER A CODE", TFGame.MenuAtlas["controls/keyboard/icon"], () =>
            {
                self.State = Domain.Models.MenuState.PrivateJoinCode.ToTFModel();
            });

            create.RightItem = join;
            join.LeftItem = create;

            var banner = BuildVersusSelectBanner();
            banner.Track(() => create.Selected, PRIVATE_CREATE_BANNER_TITLE, PRIVATE_CREATE_BANNER_LINES);
            banner.Track(() => join.Selected, PRIVATE_JOIN_BANNER_TITLE, PRIVATE_JOIN_BANNER_LINES);

            self.Add(new TowerFall.MenuItem[] { create, join, banner });
            self.ToStartSelected = create;

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void CreateRankedSelect(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();

            var queue = new NetplayMenuButton(new Vector2(100f, 90f), new Vector2(-160f, 120f), "QUEUE", "FIND A MATCH", TFGame.MenuAtlas["trialsMode"], () =>
            {
                self.State = Domain.Models.MenuState.RankedSearch.ToTFModel();
            });

            var leaderboard = new NetplayMenuButton(new Vector2(220f, 90f), new Vector2(560f, 120f), "LEADERBOARD", "TOP ARCHERS", TFGame.MenuAtlas["archivesButton"], () =>
            {
                self.State = Domain.Models.MenuState.Leaderboard.ToTFModel();
            });

            queue.RightItem = leaderboard;
            leaderboard.LeftItem = queue;

            var banner = BuildVersusSelectBanner();
            banner.Track(() => queue.Selected, RANKED_QUEUE_BANNER_TITLE, RANKED_QUEUE_BANNER_LINES);
            banner.Track(() => leaderboard.Selected, LEADERBOARD_BANNER_TITLE, LEADERBOARD_BANNER_LINES);

            var ratingBadge = new RankedRatingBadge(new Vector2(160f, 74f));
            ServiceCollections.ResolveMatchmakingService().RequestRankedRating(ratingBadge.Show);

            self.Add(new TowerFall.MenuItem[] { queue, leaderboard, ratingBadge, banner });
            self.ToStartSelected = self.OldState.ToDomainModel() == Domain.Models.MenuState.Leaderboard ? leaderboard : queue;

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void CreateLeaderboard(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.RankedSelect.ToTFModel();

            var rankToSelect = self.OldState.ToDomainModel() == Domain.Models.MenuState.PlayerProfile ? profileRank : null;
            var panel = new LeaderboardPanel(() => OnLeaderboardFailed(self), rank => OpenPlayerProfile(self, rank), rankToSelect);
            self.Add(panel);
            self.ToStartSelected = panel;

            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "BACK");

            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            Task.Run(() => matchmakingService.RequestLeaderboard(panel.OnLoaded, panel.OnFailed));

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void OnLeaderboardFailed(MainMenu self)
        {
            if (self.State.ToDomainModel() != Domain.Models.MenuState.Leaderboard)
            {
                return;
            }

            TowerFall.Sounds.ui_invalid.Play();
            Notification.Create(self, "Cannot reach the server", 10, 300);
            self.State = Domain.Models.MenuState.RankedSelect.ToTFModel();
        }

        private static void OpenPlayerProfile(MainMenu self, int? rank)
        {
            profileRank = rank;
            self.State = Domain.Models.MenuState.PlayerProfile.ToTFModel();
        }

        private static void CreatePlayerProfile(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.Leaderboard.ToTFModel();

            var panel = new PlayerProfilePanel(() => OnPlayerProfileFailed(self));
            self.Add(panel);
            self.ToStartSelected = panel;

            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "BACK");

            var rank = profileRank;
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            Task.Run(() => matchmakingService.RequestPlayerProfile(rank, panel.OnLoaded, panel.OnFailed));

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void OnPlayerProfileFailed(MainMenu self)
        {
            if (self.State.ToDomainModel() != Domain.Models.MenuState.PlayerProfile)
            {
                return;
            }

            TowerFall.Sounds.ui_invalid.Play();
            Notification.Create(self, "Cannot reach the server", 10, 300);
            self.State = Domain.Models.MenuState.Leaderboard.ToTFModel();
        }

        private static void HandleSeriesLobby(MainMenu self, string name)
        {
            if (name == "Destroy")
            {
                seriesScreen?.RemoveSelf();
                seriesScreen = null;
                return;
            }

            if (name != "Create")
            {
                return;
            }

            self.BackState = self.State;
            seriesScreen = new SeriesScreen(self);
            self.Add(seriesScreen);

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void HandleQuickPlaySearch(MainMenu self, string name)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (name == "Destroy")
            {
                self.RemoveLoader();

                if (matchmakingService.IsSearchingQuickPlay())
                {
                    Task.Run(matchmakingService.ExitQuickPlay);
                }

                return;
            }

            self.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();
            self.AddLoader("SEARCHING FOR OPPONENTS...");
            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "CANCEL");

            Task.Run(() => matchmakingService.EnterQuickPlay(
                _ => { },
                lobby => OnQuickPlayMatched(self, lobby),
                message =>
                {
                    if (self.State.ToDomainModel() != Domain.Models.MenuState.QuickPlaySearch)
                    {
                        return;
                    }

                    self.RemoveLoader();
                    TowerFall.Sounds.ui_invalid.Play();
                    Notification.Create(self, message, 10, 300);
                    self.State = Domain.Models.MenuState.NetplaySelect.ToTFModel();
                }));
        }

        private static void OnQuickPlayMatched(MainMenu self, Lobby lobby)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (self.State.ToDomainModel() != Domain.Models.MenuState.QuickPlaySearch)
            {
                Task.Run(() => matchmakingService.LeaveLobby(matchmakingService.ResetLobby, matchmakingService.ResetLobby));
                return;
            }

            self.RemoveLoader();
            Sounds.ui_click.Play();
            Notification.Create(self, "OPPONENT FOUND", 10, 200);

            PrepareMatchmadeLobby(lobby);

            self.State = MainMenu.MenuState.Rollcall;
        }

        private static void PrepareMatchmadeLobby(Lobby lobby)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var netplayManager = ServiceCollections.ResolveNetplayManager();
            var inputService = ServiceCollections.ResolveInputService();

            var localPeerId = matchmakingService.GetRoomPeerId();
            var isHost = lobby.Players.Any(pl => pl.IsHost && pl.RoomPeerId == localPeerId);
            var roomUrl = $"{NetplayPreferences.Server}/room/{lobby.RoomId}";

            netplayManager.SetRoomAndServerMode($"{roomUrl}?peer={localPeerId}", isHost);

            inputService.EnableAllControllers();
            inputService.DisableAllControllerExceptLocal();

            StateApi.Current.SetSeed(lobby.GameData.Seed);

            MainMenu.VersusMatchSettings.Variants.ApplyNetplayVariantRules();
            MainMenu.VersusMatchSettings.MatchLength = (MatchSettings.MatchLengths)lobby.GameData.MatchLength;
        }

        private static void CloseRankedCard()
        {
            rankedCard?.Close();
            rankedCard = null;
        }

        private static void HandleRankedSearch(MainMenu self, string name)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (name == "Destroy")
            {
                self.RemoveLoader();
                CloseRankedCard();

                if (self.State.ToDomainModel() == Domain.Models.MenuState.SeriesLobby)
                {
                    return;
                }

                Task.Run(matchmakingService.ExitRanked);
                ServiceCollections.ResolveInputService().EnableAllControllers();

                if (matchmakingService.GetOwnLobby().IsRanked)
                {
                    if (matchmakingService.IsConnectedToServer())
                    {
                        Task.Run(() => matchmakingService.LeaveLobby(() => { }, () => { }));
                    }

                    matchmakingService.ResetPeer();
                    matchmakingService.ResetLobby();
                }

                return;
            }

            if (name != "Create")
            {
                return;
            }

            ShowRankedSearching(self);

            Task.Run(() => matchmakingService.EnterRanked(
                lobby => OnRankedMatched(self, lobby),
                (seconds, isDeclineFree) => OnRankedConfirm(self, seconds, isDeclineFree),
                () => OnRankedReady(self),
                message => OnRankedRequeued(self, message),
                message =>
                {
                    if (self.State.ToDomainModel() != Domain.Models.MenuState.RankedSearch)
                    {
                        return;
                    }

                    self.RemoveLoader();
                    TowerFall.Sounds.ui_invalid.Play();
                    Notification.Create(self, message, 10, 300);
                    self.State = Domain.Models.MenuState.RankedSelect.ToTFModel();
                }));
        }

        private static void ShowRankedSearching(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.RankedSelect.ToTFModel();
            self.AddLoader("SEARCHING FOR AN OPPONENT...");
            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "CANCEL");
        }

        private static void OnRankedMatched(MainMenu self, Lobby lobby)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (self.State.ToDomainModel() != Domain.Models.MenuState.RankedSearch)
            {
                Task.Run(() => matchmakingService.LeaveLobby(matchmakingService.ResetLobby, matchmakingService.ResetLobby));
                return;
            }

            self.BackState = self.State;
            self.ButtonGuideB.Clear();

            Sounds.ui_clickSpecial.Play();
            CloseRankedCard();
            rankedCard = CreateRankedCard(self);
            self.Add(rankedCard);

            PrepareMatchmadeLobby(lobby);
        }

        private static RankedMatchCard CreateRankedCard(MainMenu self)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            return new RankedMatchCard(matchmakingService,
                () => Task.Run(matchmakingService.AcceptRankedMatch),
                () => DeclineRankedMatch(self));
        }

        private static void OnRankedConfirm(MainMenu self, int seconds, bool isDeclineFree)
        {
            if (self.State.ToDomainModel() != Domain.Models.MenuState.RankedSearch)
            {
                return;
            }

            self.RemoveLoader();

            if (rankedCard == null)
            {
                rankedCard = CreateRankedCard(self);
                self.Add(rankedCard);
            }

            rankedCard.Open(seconds, isDeclineFree);
        }

        private static void DeclineRankedMatch(MainMenu self)
        {
            CloseRankedCard();

            if (self.State.ToDomainModel() == Domain.Models.MenuState.RankedSearch)
            {
                self.State = Domain.Models.MenuState.RankedSelect.ToTFModel();
            }
        }

        private static void OnRankedReady(MainMenu self)
        {
            if (self.State.ToDomainModel() != Domain.Models.MenuState.RankedSearch)
            {
                return;
            }

            CloseRankedCard();
            self.RemoveLoader();
            Sounds.ui_click.Play();
            self.State = Domain.Models.MenuState.SeriesLobby.ToTFModel();
        }

        private static void OnRankedRequeued(MainMenu self, string message)
        {
            if (self.State.ToDomainModel() != Domain.Models.MenuState.RankedSearch)
            {
                return;
            }

            CloseRankedCard();
            ServiceCollections.ResolveInputService().EnableAllControllers();

            TowerFall.Sounds.ui_invalid.Play();
            Notification.Create(self, message, 10, 300);
            ShowRankedSearching(self);
        }

        //Just to prevent scrolling to
        private class StaticOptionsButton(string title) : OptionsButton(title)
        {
            protected override void OnSelect() => Wiggle();

            public override void Update()
            {
                Selected = true;
                base.Update();
            }
        }

        private static void CreatePrivateJoinCode(MainMenu self)
        {
            self.BackState = Domain.Models.MenuState.PrivateSelect.ToTFModel();

            var joinAsPlayer = true;

            var entry = new JoinCodeEntry(new Vector2(160f, 105f), code => SubmitJoinCode(self, code, joinAsPlayer), ReadClipboard);

            var role = new StaticOptionsButton("JOIN AS");
            var roleX = 160f - (45f - TFGame.Font.MeasureString("JOIN AS").X) / 2f;
            role.Position = role.TweenFrom = role.TweenTo = new Vector2(roleX, 155f);

            Action toggleRole = () => joinAsPlayer = !joinAsPlayer;
            role.SetCallbacks(() =>
            {
                role.State = joinAsPlayer ? "PLAYER" : "SPECT";
                role.CanLeft = role.CanRight = true;
            }, toggleRole, toggleRole, null);

            self.Add(entry);
            self.Add(role);
            self.ToStartSelected = entry;

            self.ButtonGuideA.SetDetails(MenuButtonGuide.ButtonModes.Confirm, "JOIN");
            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "RETURN");
            self.ButtonGuideC.SetDetails(MenuButtonGuide.ButtonModes.Alt, "PASTE");

            DynamicData.For(self).Invoke("TweenBGCameraToY", 1);
        }

        private static void DropServerConnectionIfAny()
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (matchmakingService.IsConnectedToServer())
            {
                matchmakingService.DisconnectFromServer();
                matchmakingService.ResetLobby();
                matchmakingService.ResetPeer();
            }
        }

        private static string ReadClipboard()
        {
            try
            {
                return ClipboardService.GetText() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void SubmitJoinCode(MainMenu self, string code, bool asPlayer)
        {
            if (DateTime.UtcNow < nextJoinCodeAttempt)
            {
                TowerFall.Sounds.ui_invalid.Play();
                return;
            }

            nextJoinCodeAttempt = DateTime.UtcNow.AddSeconds(3);

            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var inputService = ServiceCollections.ResolveInputService();

            inputService.DisableAllControllers();
            self.AddLoader(asPlayer ? "JOINING LOBBY" : "JOINING LOBBY AS SPECTATOR");
            Sounds.ui_click.Play();

            matchmakingService.JoinPrivate(code, asPlayer,
                lobby =>
                {
                    var (canJoin, reason) = EvaluateLobbyCompatibility(lobby);

                    if (canJoin)
                    {
                        OnJoinSuccess(self, lobby, asPlayer);
                        return;
                    }

                    ServiceCollections.ResolveLogger().LogError<MainMenuPatch>($"Refusing private lobby: {reason}");

                    Action bail = () =>
                    {
                        matchmakingService.ResetLobby();
                        matchmakingService.ResetPeer();
                        inputService.EnableAllControllers();
                        self.RemoveLoader();
                        TowerFall.Sounds.ui_invalid.Play();
                        Notification.Create(self, reason, 10, 300);
                    };

                    Task.Run(() => matchmakingService.LeaveLobby(bail, bail));
                },
                () =>
                {
                    inputService.EnableAllControllers();
                    self.RemoveLoader();
                    TowerFall.Sounds.ui_invalid.Play();
                    Notification.Create(self, "Invalid or expired code, or lobby is full", 10, 300);
                });
        }

        private static (bool canJoin, string reason) EvaluateLobbyCompatibility(Lobby newLobby)
        {
            var widerSetModApi = ServiceCollections.ResolveWiderSetModApi();

            if (newLobby.Mods.Count > 0)
            {
                foreach (var mod in newLobby.Mods)
                {
                    if (mod.Name == WiderSetModApiData.Name)
                    {
                        (bool canJoin, string reason) = WiderSetModApiData.CanUseWiderSet(mod.Data, widerSetModApi);

                        if (!canJoin)
                        {
                            return (false, reason);
                        }
                    }
                }
            }
            else if (widerSetModApi != null && widerSetModApi.IsWide)
            {
                return (false, "WIDERSET MOD ON OFF REQUIRED");
            }

            var availableVariants = MainMenu.VersusMatchSettings.Variants.Variants
                .Select(variant => variant.Title)
                .ToList();

            if (!newLobby.GameData.Variants.All(availableVariants.Contains))
            {
                return (false, "MISSING CUSTOM VARIANTS");
            }

            return (true, "");
        }

        private static void HandleCopyCodeGuide(MainMenu self, string name)
        {
            if (copyCodeGuideEntity != null)
            {
                copyCodeGuideEntity.RemoveSelf();
                copyCodeGuideEntity = null;
            }

            if (name != "Create")
            {
                return;
            }

            var ownLobby = ServiceCollections.ResolveMatchmakingService().GetOwnLobby();

            if (!ownLobby.IsPrivate || string.IsNullOrEmpty(ownLobby.JoinCode))
            {
                return;
            }

            copyCodeGuideEntity = new Monocle.Entity(-1);
            var copyCodeGuide = new MenuButtonGuide(0);
            copyCodeGuide.SetDetails(MenuButtonGuide.ButtonModes.Alt2, "COPY CODE");
            copyCodeGuideEntity.Add(copyCodeGuide);
            self.Add(copyCodeGuideEntity);
        }

        private static MainMenu.MenuState? ResolveNetplayEntryState(MainMenu self)
        {
            if (WiderSetMenu.IsSelectionState(self.OldState) || self.OldState == MainMenu.MenuState.Main)
            {
                return self.OldState;
            }

            if (self.OldState.ToDomainModel() == Domain.Models.MenuState.Changelog)
            {
                return MainMenu.MenuState.Main;
            }

            return null;
        }

        private static VersusSelectBanner BuildVersusSelectBanner()
        {
            return new VersusSelectBanner(new Vector2(160f, BANNER_Y)) { Depth = -1000 };
        }

        private static void HandleLobbyBuilder(MainMenu self, string name)
        {
            if (name == "Destroy")
            {
                if (Domain.Context.LobbyBuilderContext.IsEditing)
                {
                    var matchmakingService = ServiceCollections.ResolveMatchmakingService();
                    var lobby = matchmakingService.GetOwnLobby();

                    Domain.Context.LobbyBuilderContext.CancelEdit(lobby);
                    MainMenu.VersusMatchSettings?.Variants.ApplyVariants(lobby.GameData.Variants);
                    matchmakingService.RequestRollcallReconcile();
                }

                if (lobbyVersusModeButton != null)
                {
                    lobbyVersusModeButton.RemoveSelf();
                    lobbyVersusModeButton = null;
                }

                if (lobbyVersusCoinButton != null)
                {
                    lobbyVersusCoinButton.RemoveSelf();
                    lobbyVersusCoinButton = null;
                }

                if (lobbyVersusMapButton != null)
                {
                    lobbyVersusMapButton.RemoveSelf();
                    lobbyVersusMapButton = null;
                }

                if (lobbyVersusPlayerCountButton != null)
                {
                    lobbyVersusPlayerCountButton.RemoveSelf();
                    lobbyVersusPlayerCountButton = null;
                }

                if (lobbyVersusSeriesButton != null)
                {
                    lobbyVersusSeriesButton.RemoveSelf();
                    lobbyVersusSeriesButton = null;
                }

                if (lobbyHostRoleButton != null)
                {
                    lobbyHostRoleButton.RemoveSelf();
                    lobbyHostRoleButton = null;
                }

                if (lobbyVarianText != null)
                {
                    lobbyVarianText.RemoveSelf();
                    lobbyVarianText = null;
                }

                if (variants != null)
                {
                    foreach (var variant in variants)
                    {
                        variant.RemoveSelf();
                    }

                    variants.Clear();
                }

                if (createEntityButton != null)
                {
                    createEntityButton.RemoveSelf();
                    createEntityButton = null;
                }
            }
            else
            {
                CreateLobbyBuilder(self);
            }
        }

        private static void CreateLobbyBuilder(MainMenu self)
        {
            self.BackState = Domain.Context.LobbyBuilderContext.IsEditing
                ? MainMenu.MenuState.Rollcall
                : Domain.Context.LobbyBuilderContext.IsPrivate
                    ? Domain.Models.MenuState.PrivateSelect.ToTFModel()
                    : Domain.Models.MenuState.LobbyBrowser.ToTFModel();

            if (variants.Count == 0)
            {
                variants = MainMenu.VersusMatchSettings.Variants.BuildMenu(self, out _, out variantsMaxY);
            }

            lobbyVersusModeButton = new LobbyVersusModeButton(new Vector2(160f, 90f), new Vector2(-100f, 90f));
            self.Add(lobbyVersusModeButton);

            lobbyVersusMapButton = new LobbyVersusMapButton(new Vector2(160f, 130f), new Vector2(-100f, 210f));
            self.Add(lobbyVersusMapButton);

            lobbyVersusPlayerCountButton = new LobbyVersusPlayerCountButton(new Vector2(160f, 190f), new Vector2(420f, 105f));
            self.Add(lobbyVersusPlayerCountButton);

            lobbyVersusCoinButton = new LobbyVersusCoinButton(new Vector2(160f, 220f), new Vector2(420f, 135f));
            self.Add(lobbyVersusCoinButton);

            lobbyVersusSeriesButton = new LobbyVersusSeriesButton(new Vector2(160f, 250f), new Vector2(420f, 165f));
            self.Add(lobbyVersusSeriesButton);

            var shouldAddRoleButton = Domain.Context.LobbyBuilderContext.IsPrivate && !Domain.Context.LobbyBuilderContext.IsEditing;
            var roleRowGap = shouldAddRoleButton ? 30f : 0f;

            if (shouldAddRoleButton)
            {
                lobbyHostRoleButton = new LobbyHostRoleButton(new Vector2(160f, 280f), new Vector2(420f, 195f));
                self.Add(lobbyHostRoleButton);
            }

            lobbyVarianText = new LobbyVarianText(new Vector2(160f, 280f + roleRowGap), new Vector2(-120f, 165f));
            self.Add(lobbyVarianText);

            foreach (var variant in variants)
            {
                variant.Position.Y += 260 + roleRowGap;
            }

            self.MaxUICameraY = variantsMaxY + 290 + roleRowGap;

            var dynMainMenu = DynamicData.For(self);
            dynMainMenu.Invoke("TweenBGCameraToY", 3);
            dynMainMenu.Set("ToStartSelected", lobbyVersusModeButton);
            lobbyVersusModeButton.DownItem = lobbyVersusMapButton;
            lobbyVersusMapButton.UpItem = lobbyVersusModeButton;
            lobbyVersusMapButton.DownItem = lobbyVersusPlayerCountButton;
            lobbyVersusPlayerCountButton.UpItem = lobbyVersusMapButton;
            lobbyVersusPlayerCountButton.DownItem = lobbyVersusCoinButton;
            lobbyVersusCoinButton.UpItem = lobbyVersusPlayerCountButton;
            lobbyVersusCoinButton.DownItem = lobbyVersusSeriesButton;
            lobbyVersusSeriesButton.UpItem = lobbyVersusCoinButton;
            TowerFall.MenuItem aboveVariants = lobbyVersusSeriesButton;

            if (shouldAddRoleButton)
            {
                lobbyVersusSeriesButton.DownItem = lobbyHostRoleButton;
                lobbyHostRoleButton.UpItem = lobbyVersusSeriesButton;
                aboveVariants = lobbyHostRoleButton;
            }

            aboveVariants.DownItem = variants[0];
            variants[0].UpItem = aboveVariants;
            variants[1].UpItem = aboveVariants;
            variants[2].UpItem = aboveVariants;
            variants[3].UpItem = aboveVariants;

            self.Add(variants);

            try
            {
                createEntityButton = new Monocle.Entity();
                var createButton = new MenuButtonGuide(4);
                createButton.SetDetails(MenuButtonGuide.ButtonModes.Start, Domain.Context.LobbyBuilderContext.IsEditing
                    ? "UPDATE LOBBY"
                    : Domain.Context.LobbyBuilderContext.IsPrivate ? "CREATE PRIVATE LOBBY" : "CREATE LOBBY");
                createEntityButton.Add(createButton);
                self.Add(createEntityButton);

                self.ButtonGuideA.SetDetails(MenuButtonGuide.ButtonModes.Confirm, "VARIANT SELECT");
                self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "CANCEL");
            }
            catch (System.Exception ex)
            {
                var logger = ServiceCollections.ResolveLogger();
                logger.LogError<MainMenuPatch>("Error when creating lobby builder menu", ex);
            }

            Sounds.ui_startGame.Play();
        }

        private static void HandleLobbyBrowser(MainMenu self, string name)
        {
            if (name == "Destroy")
            {
                self.DeleteAll<LobbyInfos>();

                if (lobbyPanel != null)
                {
                    lobbyPanel.RemoveSelf();
                    lobbyPanel = null;
                }

                if (lobbies != null)
                {
                    foreach (var lobby in lobbies.ToArray())
                    {
                        lobby.RemoveSelf();
                    }
                    lobbies.Clear();
                }

                if (noMsg != null)
                {
                    noMsg.RemoveSelf();
                    noMsg = null;
                }

                if (spectateEntityButton != null)
                {
                    spectateEntityButton.RemoveSelf();
                    spectateEntityButton = null;
                }
            }
            else
            {
                TFGameExtensions.ResetVersusChoices();
                CreateLobbyBrowser(self);
            }
        }

        private static string GetMissingVariantsMessage(ICollection<string> names)
        {
            const float MaxWidth = 290f;

            var shown = new List<string>();

            foreach (var name in names)
            {
                var candidate = new List<string>(shown) { name };

                if (shown.Count > 0 && TowerFall.TFGame.Font.MeasureString(MissingVariantsMessage(candidate, names.Count)).X > MaxWidth)
                {
                    break;
                }

                shown.Add(name);
            }

            return MissingVariantsMessage(shown, names.Count);
        }

        private static string MissingVariantsMessage(ICollection<string> shown, int total)
        {
            var hidden = total - shown.Count;
            var suffix = hidden > 0 ? $" +{hidden} MORE" : "";

            return $"CAN'T JOIN - MISSING VARIANTS: {string.Join(", ", shown)}{suffix}";
        }

        private static void CreateLobbyBrowser(MainMenu self)
        {
            if (!MainMenu.VersusMatchSettings.ApplyNetplayMode())
            {
                ServiceCollections.ResolveLogger().LogError<MainMenuPatch>("Netplay game mode is not registered", null);
            }

            MatchVariantsPatchs.DisableUnauthorized(MainMenu.VersusMatchSettings.Variants);

            if (variants.Count == 0)
            {
                variants = MainMenu.VersusMatchSettings.Variants.BuildMenu(self, out _, out variantsMaxY);
                self.MaxUICameraY = variantsMaxY;
            }

            self.AddLoader("FINDING LOBBIES...");

            self.BackState = Domain.Models.MenuState.NetplaySelect.ToTFModel();

            var inputService = ServiceCollections.ResolveInputService();
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            matchmakingService.ResetLobby();
            inputService.DisableAllControllers();
            matchmakingService.ResetLobbies();

            Task.Run(async () =>
            {
                try
                {
                    await matchmakingService.GetLobbies(OnRetrieveSuccess, () =>
                    {
                        self.RemoveLoader();
                        Notification.Create(self, "Failed to retrieve lobbies...");
                        Sounds.ui_invalid.Play();
                        inputService.EnableAllControllers();
                    });
                }
                catch (Exception ex)
                {
                    var logger = ServiceCollections.ResolveLogger();
                    logger.LogError<MainMenuPatch>("Error when creating lobby browser menu", ex);
                }
            });
        }



        private static void RenderQuickPlayStarting(Domain.Ports.IMatchmakingService matchmakingService)
        {
            if (!matchmakingService.IsQuickPlayStarting())
            {
                return;
            }

            RenderBannerWithDots("MATCH STARTING");
        }

        private static bool Alt2Pressed()
        {
            if (MenuInput.Alt2)
            {
                return true;
            }

            foreach (var input in TFGame.PlayerInputs)
            {
                if (input != null && input.MenuAlt2)
                {
                    return true;
                }
            }

            return ServiceCollections.ResolveMatchmakingService().IsSpectator() && RawMenuInput.IsButtonPressed(RawMenuButton.Alt2);
        }

        private static void CopyPrivateCodeToClipboard(MainMenu self, Domain.Ports.IMatchmakingService matchmakingService)
        {
            var ownLobby = matchmakingService.GetOwnLobby();
            var logger = ServiceCollections.ResolveLogger();

            if (!ownLobby.IsPrivate || string.IsNullOrEmpty(ownLobby.JoinCode))
            {
                return;
            }

            try
            {
                ClipboardService.SetText(ownLobby.JoinCode);
                Sounds.ui_click.Play();
                Notification.Create(self, "CODE COPIED");
                logger.LogDebug<MainMenuPatch>("Join code copied to clipboard");
            }
            catch (Exception ex)
            {
                logger.LogError<MainMenuPatch>("Failed to copy join code to clipboard", ex);
                TowerFall.Sounds.ui_invalid.Play();
            }
        }

        private static void RenderCheckingConnections(Domain.Ports.IMatchmakingService matchmakingService)
        {
            if (!matchmakingService.IsCheckingConnections())
            {
                return;
            }

            RenderBannerWithDots("CHECKING CONNECTIONS");
        }

        private static void RenderBannerWithDots(string label)
        {
            const long dotStepMs = 400;

            var position = new Vector2(160f, 225f);
            var text = $"{label} ";
            var dots = (int)(Environment.TickCount64 / dotStepMs % 3) + 1;
            var left = MathF.Floor(position.X - TFGame.Font.MeasureString($"{text}...").X / 2f);

            Monocle.Draw.OutlineTextureCentered(TFGame.MenuAtlas["portraits/readyBanner"], position, Color.White);
            Monocle.Draw.OutlineTextJustify(TFGame.Font, text + new string('.', dots), new Vector2(left, position.Y - 2f), Color.White, Color.Black, new Vector2(0f, 0.5f));
        }

        private static void RenderWaitingForHost(Domain.Ports.IMatchmakingService matchmakingService)
        {
            if (!matchmakingService.IsWaitingForHostStart())
            {
                return;
            }

            var position = new Vector2(160f, 225f);

            Monocle.Draw.OutlineTextureCentered(TFGame.MenuAtlas["portraits/readyBanner"], position, Color.White);
            Monocle.Draw.OutlineTextCentered(TFGame.Font, "WAITING FOR HOST", position - Vector2.UnitY * 2f, Color.White, Color.Black);
        }

        // [HarmonyPostfix]
        // [HarmonyPatch("Update")]
        // public static void MainMenu_Update_Prefix(MainMenu __instance)
        // {
        //     var netplayManager = ServiceCollections.ResolveNetplayManager();

        //     //if (TowerFall.MainMenu.VersusMatchSettings != null && __instance.State == TowerFall.MainMenu.MenuState.VersusOptions)
        //     //{
        //     //    if (MenuInput.Back)
        //     //    {
        //     //        __instance.State = TowerFall.MainMenu.MenuState.Main;
        //     //        return false;
        //     //    }
        //     //}
        // }

        private static void OnRetrieveSuccess()
        {
            var inputService = ServiceCollections.ResolveInputService();
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var logger = ServiceCollections.ResolveLogger();

            inputService.EnableAllControllers();

            var self = TFGame.Instance.Scene as TowerFall.MainMenu;

            self.ButtonGuideA.SetDetails(MenuButtonGuide.ButtonModes.Confirm, "JOIN");
            self.ButtonGuideB.SetDetails(MenuButtonGuide.ButtonModes.Back, "RETURN");
            self.ButtonGuideC.SetDetails(MenuButtonGuide.ButtonModes.Start, "CREATE");
            self.ButtonGuideD.SetDetails(MenuButtonGuide.ButtonModes.Alt, "REFRESH");

            if (spectateEntityButton == null)
            {
                spectateEntityButton = new Monocle.Entity(-1);
                var spectateButton = new MenuButtonGuide(4);
                spectateButton.SetDetails(MenuButtonGuide.ButtonModes.Alt2, "SPECTATE");
                spectateEntityButton.Add(spectateButton);
                self.Add(spectateEntityButton);
            }

            self.RemoveLoader();

            var reslobbies = matchmakingService.GetLobbies();

            if (noMsg != null && reslobbies.Any())
            {
                noMsg.RemoveSelf();
                noMsg = null;
            }

            if (lobbies.Count == 0 && reslobbies.Any() || lobbies.Count != reslobbies.Count())
            {
                var dynMainMenu = DynamicData.For(self);
                var dynCamera = DynamicData.For(self.UILayer);

                lobbyPanel = new LobbyPanel(225, 110);
                var maxY = 50.0f;

                var lobb = reslobbies.ToArray();
                for (int i = 0; i < lobb.Length; i++)
                {
                    var newLobby = lobb[i];

                    if (newLobby == null)
                    {
                        logger.LogError<MainMenuPatch>("Lobby is null?");

                        continue;
                    }

                    if (newLobby.Mods.Count > 0)
                    {
                        foreach (var mod in newLobby.Mods)
                        {
                            if (mod.Name == WiderSetModApiData.Name)
                            {
                                (bool canJoin, string reason) = WiderSetModApiData.CanUseWiderSet(mod.Data, ServiceCollections.ResolveWiderSetModApi());

                                newLobby.CanNotJoinReason = reason;
                                newLobby.CanJoin = canJoin;
                            }
                        }
                    }
                    else
                    {
                        var widerSetModApi = ServiceCollections.ResolveWiderSetModApi();
                        if (widerSetModApi != null && widerSetModApi.IsWide)
                        {
                            newLobby.CanNotJoinReason = "WIDERSET MOD ON OFF REQUIRED";
                            newLobby.CanJoin = false;
                        }
                    }

                    if (newLobby.CanJoin)
                    {
                        var variantsToggle = variants
                           .Where(v => v is VariantToggle)
                           .Select(v => (v as VariantToggle).Variant.Title)
                       .ToList();

                        newLobby.MissingVariants = newLobby.GameData.Variants.Where(str => !variantsToggle.Contains(str)).ToList();

                        if (newLobby.MissingVariants.Count > 0)
                        {
                            logger.LogError<MainMenuPatch>("Can't join lobby because of custom variants");
                            newLobby.CanNotJoinReason = "MISSING CUSTOM VARIANTS";
                            newLobby.CanJoin = false;
                        }
                    }

                    if (newLobby.CanJoin && Domain.Interop.NetplayGameModes.MissingMode(newLobby) is string missingMode)
                    {
                        logger.LogError<MainMenuPatch>("Can't join lobby because of its game mode");
                        newLobby.CanNotJoinReason = $"NEEDS {missingMode}";
                        newLobby.CanJoin = false;
                    }

                    LobbyInfos infos = null;

                    Action onClick = () =>
                    {
                        var current = infos.Lobby;

                        if (current.IsSpectateOnly)
                        {
                            Notification.Create(self, current.InGame ? "MATCH IN PROGRESS, SPECTATE ONLY" : current.IsSeriesInProgress ? "SERIES IN PROGRESS, SPECTATE ONLY" : "LOBBY FULL, SPECTATE ONLY");
                            TowerFall.Sounds.ui_invalid.Play();
                            return;
                        }

                        if (!newLobby.CanJoin)
                        {
                            logger.LogError<MainMenuPatch>($"Can't join lobby because of custom mod: {newLobby.CanNotJoinReason}");

                            Notification.Create(self, newLobby.MissingVariants.Count > 0 ? GetMissingVariantsMessage(newLobby.MissingVariants) : $"CAN'T JOIN - {newLobby.CanNotJoinReason}");

                            TowerFall.Sounds.ui_invalid.Play();
                            return;
                        }

                        var localPlayers = ServiceCollections.ResolveInputService().GetLocalPlayerCount();

                        if (current.MaxPlayers - current.Players.Count < localPlayers)
                        {
                            Notification.Create(self, $"NOT ENOUGH SEATS FOR {localPlayers} PLAYERS");
                            TowerFall.Sounds.ui_invalid.Play();
                            return;
                        }

                        if (string.IsNullOrEmpty(newLobby.RoomId))
                        {
                            logger.LogError<MainMenuPatch>("Lobby to join is null?");
                            return;
                        }

                        inputService.DisableAllControllers();

                        self.AddLoader("JOINING LOBBY");

                        matchmakingService.JoinLobby(newLobby.RoomId, true, () => OnJoinSuccess(self, newLobby, true), () => OnFailedToJoinLobby(self));
                    };

                    infos = new LobbyInfos(self, new Vector2(5.0f, maxY), newLobby, onClick, lobbyPanel);

                    lobbies.Add(infos);
                    if (i != 0)
                    {
                        lobbies[i - 1].DownItem = infos;
                        infos.UpItem = lobbies[i - 1];
                    }

                    if (i == 0)
                    {
                        dynMainMenu.Set("ToStartSelected", infos);
                        infos.Selected = true;
                    }

                    dynCamera.Invoke("Add", infos, false);

                    maxY += 35.0f;
                }

                self.MaxUICameraY = maxY;

                dynCamera.Invoke("Add", lobbyPanel, false);
                dynMainMenu.Invoke("TweenBGCameraToY", 1);

                inputService.EnableAllControllers();
                return;
            }

            foreach (var lobby in reslobbies.ToArray())
            {
                var lob = lobbies.Where(l => l.Lobby.RoomId == lobby.RoomId).FirstOrDefault();
                if (lob != null)
                {
                    lob.UpdateLobby(lobby);
                }
            }

            if (lobbies.Count == 0)
            {
                if (noMsg == null)
                {
                    noMsg = new Text("NO LOBBIES FOUND");

                    noMsg.Position = new Vector2(100, 100);
                    self.Add(noMsg);

                    inputService.EnableAllControllers();
                }
            }
        }

        private static void AddWiderSetLobbyMod(Lobby lobby)
        {
            var widerSetModApi = ServiceCollections.ResolveWiderSetModApi();

            if (widerSetModApi == null)
            {
                return;
            }

            lobby.Mods.Add(new Domain.Models.WebSocket.CustomMod
            {
                Name = WiderSetModApiData.Name,
                Data = new Dictionary<string, string>
                {
                    { "IsWide", widerSetModApi.IsWide.ToString() },
                    { Domain.Models.WebSocket.CustomMod.VersionKey, ServiceCollections.ResolveModCollections()?.GetVersion(WiderSetModApiData.Name) ?? "" }
                }
            });
        }

        private static void CatalogLobbyMods(Lobby lobby, ICollection<string> enabledTitles)
        {
            lobby.Mods.Clear();

            var catalog = ServiceCollections.ResolveModCollections();

            var owners = MainMenu.VersusMatchSettings.Variants.CustomVariants
                .Where(custom => custom.Key.Contains('/') && custom.Value != null && enabledTitles.Contains(custom.Value.Title))
                .Select(custom => custom.Key.Substring(0, custom.Key.IndexOf('/')))
                .ToList();

            if (Domain.Interop.NetplayGameModes.ModNameOf(lobby.GameData.Mode) is string modeOwner)
            {
                owners.Add(modeOwner);
            }

            foreach (var owner in owners.Distinct())
            {
                lobby.Mods.Add(new Domain.Models.WebSocket.CustomMod
                {
                    Name = owner,
                    Data = new Dictionary<string, string>
                    {
                        { Domain.Models.WebSocket.CustomMod.VersionKey, catalog?.GetVersion(owner) ?? "" }
                    }
                });
            }
        }

        private static void NotifyOnVersionMismatch(MainMenu self, Lobby lobby)
        {
            var catalog = ServiceCollections.ResolveModCollections();

            var mismatches = lobby.Mods
                .Where(mod => mod.Data != null
                    && mod.Data.TryGetValue(Domain.Models.WebSocket.CustomMod.VersionKey, out var host)
                    && !string.IsNullOrEmpty(host)
                    && catalog?.GetVersion(mod.Name) is string installed
                    && installed != host)
                .Select(mod => $"{ShortModName(mod.Name)} {catalog.GetVersion(mod.Name)} (HOST {mod.Data[Domain.Models.WebSocket.CustomMod.VersionKey]})")
                .ToList();

            if (mismatches.Count == 0)
            {
                return;
            }

            var extra = mismatches.Count > 1 ? $" +{mismatches.Count - 1} MORE" : "";

            Sounds.ui_clickSpecial.Play();
            Notification.Create(self, $"{mismatches[0]}{extra} - MAY NOT WORK".ToUpperInvariant());
        }

        private static string ShortModName(string name)
        {
            var separator = name.LastIndexOf('.');

            return separator > 0 && separator < name.Length - 1 ? name.Substring(separator + 1) : name;
        }

        private static void OnJoinSuccess(MainMenu self, Lobby newLobby, bool isPlayer)
        {
            var inputService = ServiceCollections.ResolveInputService();
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var netplayManager = ServiceCollections.ResolveNetplayManager();

            var joined = matchmakingService.GetOwnLobby();

            if (!joined.IsEmpty && joined.RoomId == newLobby.RoomId)
            {
                newLobby = joined;
            }

            self.RemoveLoader();
            Sounds.ui_click.Play();

            var roomUrl = $"{NetplayPreferences.Server}/room/{newLobby.RoomId}";

            if (isPlayer)
            {
                netplayManager.SetRoomAndServerMode($"{roomUrl}?peer={matchmakingService.GetRoomPeerId()}", newLobby.Players.Any(pl => pl.IsHost && pl.RoomPeerId == matchmakingService.GetRoomPeerId()));
            }
            else
            {
                netplayManager.SetSpectatorMode(
                    $"{roomUrl}?peer={matchmakingService.GetRoomPeerId()}",
                    newLobby.Players.FirstOrDefault(pl => pl.IsHost)?.RoomPeerId);
            }

            matchmakingService.UpdateOwnLobby(newLobby);
            inputService.EnableAllControllers();
            inputService.DisableAllControllerExceptLocal();

            if (isPlayer)
            {
                var ownPlayer = newLobby.Players.FirstOrDefault(pl => pl.RoomPeerId == matchmakingService.GetRoomPeerId() && !pl.IsGuest);

                if (ownPlayer != null)
                {
                    ownPlayer.CustomVariants = MainMenu.VersusMatchSettings.Variants.CustomVariantTitles();
                    ownPlayer.UseInstantReplay = NetplayOptions.UseInstantReplay;
                    Task.Run(() => matchmakingService.UpdatePlayer(ownPlayer, () => { }, () => { }));
                }
            }

            StateApi.Current.SetSeed(newLobby.GameData.Seed);

            if (newLobby.IsQuickPlay || newLobby.IsRanked)
            {
                MainMenu.VersusMatchSettings.Variants.ApplyNetplayVariantRules();
            }
            else
            {
                MainMenu.VersusMatchSettings.Variants.ApplyVariants(newLobby.GameData.Variants);
            }

            MainMenu.VersusMatchSettings.MatchLength = (MatchSettings.MatchLengths)newLobby.GameData.MatchLength;

            if (!isPlayer)
            {
                ApplyLobbyWideForSpectator(newLobby);
            }

            if (!isPlayer && newLobby.InGame)
            {
                MainMenu.GotoVersusLevelSelect();
                return;
            }

            self.State = !isPlayer && newLobby.IsSeriesInProgress ? Domain.Models.MenuState.SeriesLobby.ToTFModel() : MainMenu.MenuState.Rollcall;

            NotifyOnVersionMismatch(self, newLobby);

            //if (MainMenu.VersusMatchSettings.Variants.ContainsCustomVariant(newLobby.GameData.Variants))
            //{
            //    Sounds.ui_clickSpecial.Play(160, 4);
            //    Notification.Create(self, $"Be CAREFUL! Custom variants might not work properly", 15, 500);
            //}
        }

        private static void ApplyLobbyWideForSpectator(Lobby lobby)
        {
            var widerSetModApi = ServiceCollections.ResolveWiderSetModApi();
            var data = lobby.Mods?.FirstOrDefault(mod => mod?.Name == WiderSetModApiData.Name)?.Data;

            if (widerSetModApi == null || data == null
                || !data.TryGetValue("IsWide", out var raw) || !bool.TryParse(raw, out var wide)
                || widerSetModApi.IsWide == wide)
            {
                return;
            }

            widerSetModApi.IsWide = wide;

            var screen = Monocle.Engine.Instance?.Screen;

            if (screen != null)
            {
                screen.PadOffset = wide ? -50f : 0f;
            }
        }

        private static void OnFailedToJoinLobby(MainMenu self)
        {
            var inputService = ServiceCollections.ResolveInputService();

            Notification.Create(self, $"Failed to join lobby: either full, gone, or already started", 15, 450);

            inputService.EnableAllControllers();
            self.RemoveLoader();
            TowerFall.Sounds.ui_invalid.Play();

            foreach (var lobby in lobbies.ToArray())
            {
                lobby.RemoveSelf();
            }

            lobbies.Clear();
            if (lobbyPanel != null)
            {
                lobbyPanel.RemoveSelf();
                lobbyPanel = null;
            }
        }
    }


}
