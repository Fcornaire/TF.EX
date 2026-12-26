using Microsoft.Xna.Framework;
using Monocle;
using TF.EX.Domain.Models;
using TowerFall;

namespace TF.EX.Domain.CustomComponent
{
    public class LobbyVersusPlayerCountButton : LobbyBorderButton
    {
        private const int DEFAULT_PLAYERS = 2;

        private int MinPlayers => Math.Min(Constants.MAX_LOBBY_PLAYERS, new[]
        {
            Interop.NetplayGameModes.Resolve(ownLobby.GameData.Mode)?.MinimumPlayers ?? 2,
            NetplayPreferences.MinLobbySize(ServiceCollections.ResolveInputService().GetLocalPlayerCount()),
            Context.LobbyBuilderContext.IsEditing ? ownLobby.Players.Count : 0,
        }.Max());

        public LobbyVersusPlayerCountButton(Vector2 position, Vector2 tweenFrom) : base(position, tweenFrom, 168, 34)
        {
            if (ownLobby.MaxPlayers < MinPlayers || ownLobby.MaxPlayers > Constants.MAX_LOBBY_PLAYERS)
            {
                ownLobby.MaxPlayers = Math.Max(DEFAULT_PLAYERS, MinPlayers);
            }

            UpdateSides(ownLobby.MaxPlayers);
        }

        public override void Update()
        {
            base.Update();

            if (ownLobby.IsSeriesLobby)
            {
                UpdateSeriesShape();
                return;
            }

            if (!base.Selected)
            {
                return;
            }

            if (MenuInput.Right && ownLobby.MaxPlayers < Constants.MAX_LOBBY_PLAYERS)
            {
                Sounds.ui_move2.Play();
                ownLobby.MaxPlayers++;
                base.OnConfirm();
                UpdateSides(ownLobby.MaxPlayers);
            }
            else if (MenuInput.Left && ownLobby.MaxPlayers > MinPlayers)
            {
                Sounds.ui_move2.Play();
                ownLobby.MaxPlayers--;
                base.OnConfirm();
                UpdateSides(ownLobby.MaxPlayers);
            }
            else
            {
                UpdateSides(ownLobby.MaxPlayers);
            }
        }

        private void UpdateSides(int maxPlayers)
        {
            DrawRight = maxPlayers < Constants.MAX_LOBBY_PLAYERS;
            DrawLeft = maxPlayers > MinPlayers;
        }

        private void UpdateSeriesShape()
        {
            var isLocked = Context.LobbyBuilderContext.IsEditing;
            var canSwitch = !isLocked && LobbyVersusSeriesButton.IsDuelAllowed;
            var isTeams = ownLobby.MaxPlayers == LobbyVersusSeriesButton.TEAM_PLAYERS;

            DrawLeft = canSwitch && isTeams;
            DrawRight = canSwitch && !isTeams;

            if (!canSwitch || !base.Selected)
            {
                return;
            }

            if (MenuInput.Right && !isTeams || MenuInput.Left && isTeams)
            {
                Sounds.ui_move2.Play();
                ownLobby.MaxPlayers = isTeams ? LobbyVersusSeriesButton.DUEL_PLAYERS : LobbyVersusSeriesButton.TEAM_PLAYERS;
                LobbyVersusSeriesButton.EnforceSeriesRules(ownLobby);
                base.OnConfirm();
            }
        }

        public override void Render()
        {
            var detail = ownLobby.IsSeriesLobby
                ? $"{ownLobby.MaxPlayers} ARCHERS - {LobbyVersusSeriesButton.ShapeName(ownLobby)}"
                : $"{ownLobby.MaxPlayers} ARCHERS";

            Draw.OutlineTextCentered(TFGame.Font, "LOBBY SIZE", Position + new Vector2(0f, -6f), base.DrawColor, 2f);
            Draw.OutlineTextCentered(TFGame.Font, detail, Position + new Vector2(0f, 6f), base.DrawColor, 1f);

            base.Render();
        }
    }
}
