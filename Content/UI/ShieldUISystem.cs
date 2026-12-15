using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using OurMod.Content.Others;

namespace OurMod.Content.UI
{
    public class ShieldUISystem : ModSystem
    {
        // ———— 布局参数（位置/大小觉得不对就改这几个数）————
        // 血条在屏幕右上角，所以护盾信息也放右上角：
        // 数值文本“左边缘”距屏幕右边缘 DistanceFromRight，距屏幕顶部 DistanceFromTop。
        private const float DistanceFromTop = 24f;      // 距屏幕顶部
        private const float DistanceFromRight = 400f;   // 距屏幕右边缘（数值文本的左边缘）
        private const float IconSize = 32f;             // 图标贴图本身就是 32×32，1:1 显示
        private const float IconGap = 6f;               // 图标与数值文本之间的间距

        // ———— 贴图与透明度 ————
        // 玩家身上的光罩贴图（64×64，光环直径 52px，正好包住玩家）
        private const string BubbleTexturePath = "OurMod/Content/Others/ShieldBubble";
        // UI 图标专用贴图（32×32，与光罩是两套尺寸）
        private const string IconTexturePath = "OurMod/Content/Others/ShieldBubbleIcon";
        // 光罩的整体不透明度（0~1）：想更淡就改小，想更实就加大
        private const float BubbleOpacity = 0.85f;

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            // ① 世界层：玩家身上的护盾光罩。
            //    InterfaceScaleType.Game 用的是 Main.GameViewMatrix（世界坐标矩阵），
            //    所以直接拿 Main.LocalPlayer.Center 这种世界坐标绘制就行，
            //    不用减 Main.screenPosition，镜头移动和缩放会自动跟上。
            //    插在列表最前面 => 画在世界之上、其它 UI 之下。
            layers.Insert(0, new LegacyGameInterfaceLayer(
                "OurMod: Shield Bubble",
                delegate
                {
                    DrawShieldBubble();
                    return true;
                },
                InterfaceScaleType.Game));

            // ② 界面层：护盾数值 + 图标，插在资源条（血条/魔力条）之后
            int resourceBarIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
            if (resourceBarIndex == -1) return;

            layers.Insert(resourceBarIndex + 1, new LegacyGameInterfaceLayer(
                "OurMod: Shield Display",
                delegate
                {
                    DrawShieldUI();
                    return true;
                },
                InterfaceScaleType.UI));
        }

        // ———— 玩家身上的护盾光罩 ————
        private static void DrawShieldBubble()
        {
            if (Main.gameMenu) return;

            Player player = Main.LocalPlayer;
            if (!player.active || player.dead) return;

            ShieldPlayer shieldPlayer = player.GetModPlayer<ShieldPlayer>();
            if (shieldPlayer.CurrentShield <= 0) return;    // 没有护盾就不画

            Texture2D bubble = ModContent.Request<Texture2D>(BubbleTexturePath, AssetRequestMode.ImmediateLoad).Value;

            Main.spriteBatch.Draw(
                bubble,
                player.Center,                                              // 玩家中心（世界坐标）
                null,
                Color.White * BubbleOpacity,                                // 透明度在代码里调
                0f,
                new Vector2(bubble.Width * 0.5f, bubble.Height * 0.5f),     // 原点取贴图中心 => 以玩家为中心
                1f,
                SpriteEffects.None,
                0f);
        }

        // ———— 血条旁的护盾数值 ————
        private static void DrawShieldUI()
        {
            ShieldPlayer shieldPlayer = Main.LocalPlayer.GetModPlayer<ShieldPlayer>();
            int shield = shieldPlayer.CurrentShield;
            if (shield <= 0) return;    // 没有护盾就不显示

            Texture2D icon = ModContent.Request<Texture2D>(IconTexturePath, AssetRequestMode.ImmediateLoad).Value;

            string text = $"Shield: {shield}";
            Vector2 textSize = FontAssets.MouseText.Value.MeasureString(text);

            // 数值文本的左上角（右上角布局）
            Vector2 textPos = new Vector2(Main.screenWidth - DistanceFromRight, DistanceFromTop);

            // 图标放在数值左侧，并与文本垂直居中对齐
            Vector2 iconPos = new Vector2(
                textPos.X - IconGap - IconSize,
                textPos.Y + (textSize.Y - IconSize) * 0.5f);

            // 透明度（这里指“透明程度”，0 = 完全不透明）：
            // 护盾满（300）时为 0（最清晰），护盾越少越透明。
            float alpha = MathHelper.Clamp(shield / (float)ShieldPlayer.MaxShield, 0f, 1f);

            Main.spriteBatch.Draw(
                icon,
                iconPos,
                null,
                Color.White * alpha,
                0f,
                Vector2.Zero,
                1f,                     // 1:1 绘制，不缩放
                SpriteEffects.None,
                0f);

            Utils.DrawBorderString(Main.spriteBatch, text, textPos, Color.Cyan);
        }
    }
}

//玩家被护盾包裹的特效部分暂未实现，不知道代码哪里的问题，检查不出来