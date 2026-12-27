using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>A monster row: its own sprite, name and a Spawn button.</summary>
    internal sealed class MonsterOption : MenuOption
    {
        private readonly MonsterKind kind;
        private readonly Func<int> amount;
        private Monster? preview;
        private bool previewFailed;

        public MonsterOption(MonsterKind kind, Func<int> amount) : base(kind.Id, kind.Name)
        {
            this.kind = kind;
            this.amount = amount;
            this.HostOnly = true;
            this.Keywords = $"monster spawn {kind.Group} {kind.Keywords}";
            this.Description = kind.MineOnly
                ? Tr.F($"Spawn {kind.Name}s around you. Mine floors only: it digs up the ground.")
                : Tr.F($"Spawn {kind.Name}s around you on free tiles.");
            this.Available = () => MonstersModule.CanSpawn(kind);
        }

        public override int Height => 64;

        private string ButtonText => Tr.F($"Spawn {this.amount()}");
        private Rectangle Btn
        {
            get
            {
                int w = Math.Max(120, Ui.ButtonWidth(this.ButtonText));
                return new Rectangle(this.ControlRight - w, this.Bounds.Center.Y - 22, w, 44);
            }
        }

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            this.DrawSprite(b, enabled);
            string label = this.Label;
            if (!enabled)
                label += $" ({MonstersModule.WhyNot(this.kind, this.HostOnly)})";
            Ui.Label(b, label, this.Bounds, LabelX, this.Btn.X - 12 - this.Bounds.X - LabelX, enabled ? Game1.textColor : Ui.Disabled);
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
            => Ui.Button(b, this.Btn, this.ButtonText, this.Btn.Contains(mouse), enabled);

        /// <summary>Draw the first frame of the monster's own sprite, fitted into the 48px icon box.</summary>
        private void DrawSprite(SpriteBatch b, bool enabled)
        {
            var box = new Rectangle(this.Bounds.X + 14, this.Bounds.Center.Y - 24, 48, 48);
            if (this.kind.Icon != null)
            {
                Texture2D? icon = null;
                try { icon = this.kind.Icon(); } catch { }
                if (icon != null)
                {
                    b.Draw(icon, box, enabled ? Color.White : Color.Gray * 0.7f);
                    return;
                }
            }
            var monster = this.Preview();
            Texture2D? texture = null;
            Rectangle source = Rectangle.Empty;
            try
            {
                texture = monster?.Sprite?.Texture;
                source = monster?.Sprite?.SourceRect ?? Rectangle.Empty;
            }
            catch
            {
                this.previewFailed = true;
                this.preview = null;
            }

            if (texture == null || source.Width <= 0 || source.Height <= 0)
            {
                Ui.IconAt(b, "skull", box.X, box.Y, 48, enabled ? null : Color.Gray * 0.7f);
                return;
            }

            float scale = Math.Min(box.Width / (float)source.Width, box.Height / (float)source.Height);
            scale = Math.Min(scale, 3f);
            var size = new Vector2(source.Width * scale, source.Height * scale);
            var pos = new Vector2(box.Center.X - size.X / 2, box.Center.Y - size.Y / 2);
            Color tint = Tint(monster!);
            if (!enabled)
                tint = Color.Gray * 0.7f;
            b.Draw(texture, pos, source, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }

        private Monster? Preview()
        {
            if (this.preview != null || this.previewFailed)
                return this.preview;
            try
            {
                this.preview = MonstersModule.CreatePreview(this.kind);
            }
            catch
            {
                this.previewFailed = true;
            }
            return this.preview;
        }

        private static Color Tint(Monster m)
        {
            switch (m)
            {
                case GreenSlime slime when slime.prismatic.Value:
                    return Utility.GetPrismaticColor();
                case GreenSlime slime when slime.Name == "Tiger Slime":
                    return Color.White;
                case GreenSlime slime:
                    return slime.color.Value;
                case BigSlime big:
                    return big.c.Value;
                case MetalHead head:
                    return head.c.Value;
                default:
                    return Color.White;
            }
        }

        public override void OnClick(int x, int y)
        {
            if (this.Btn.Contains(x, y))
                this.QuickActivate();
        }

        public override bool QuickActivate()
        {
            if (!this.Enabled)
            {
                Game1.playSound("cancel");
                return true;
            }
            MonstersModule.Spawn(this.kind, this.amount());
            return true;
        }

        public override Point FocusPoint => this.Btn.Center;
    }
}
