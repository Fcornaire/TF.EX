using Microsoft.Xna.Framework;
using Monocle;
using TF.EX.Domain.Models.WebSocket.Server;
using TowerFall;

namespace TF.EX.Domain.CustomComponent
{
    public class RankedRatingBadge : TowerFall.MenuItem
    {
        private const float LineGap = 12f;

        private static readonly Color LabelColor = Calc.HexToColor("FFDC6B");

        private RankedRating rankedRating;
        private float alpha;
        private bool tweeningOut;

        public RankedRatingBadge(Vector2 position) : base(position)
        {
            LayerIndex = -1;
        }

        public void Show(RankedRating rankedRating)
        {
            this.rankedRating = rankedRating;
        }

        public override void Update()
        {
            base.Update();

            var target = !tweeningOut && rankedRating != null ? 1f : 0f;
            alpha = Calc.Approach(alpha, target, 0.08f * Engine.TimeMult);
        }

        public override void Render()
        {
            if (rankedRating == null || alpha <= 0f)
            {
                return;
            }

            if (rankedRating.Rating is int rating)
            {
                DrawLine("RATING", -LineGap, LabelColor, 1f);
                DrawLine(rating.ToString(), 0f, Color.White, 2f);

                if (rankedRating.Rank is int rank)
                {
                    DrawLine($"RANK {rank}", LineGap, LabelColor, 1f);
                }

                return;
            }

            DrawLine("UNRANKED", -LineGap, LabelColor, 1f);
            DrawLine(rankedRating.SeriesLeft.ToString(), 0f, Color.White, 2f);
            DrawLine("SERIES", LineGap, LabelColor, 1f);
            DrawLine("TO PLAY", LineGap + 8f, LabelColor, 1f);
        }

        public override void TweenIn()
        {
            tweeningOut = false;
        }

        public override void TweenOut()
        {
            tweeningOut = true;
        }

        protected override void OnSelect()
        {
        }

        protected override void OnDeselect()
        {
        }

        protected override void OnConfirm()
        {
        }

        private void DrawLine(string text, float offsetY, Color color, float scale)
        {
            Draw.OutlineTextJustify(TFGame.Font, text, Position + new Vector2(0f, offsetY), color * alpha, Color.Black * alpha, new Vector2(0.5f, 0.5f), scale);
        }
    }
}
