using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace OurMod.Content.Projectiles
{
    public class StarWarning : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 2560;
            Projectile.height = 4;
            Projectile.hostile = false;     //友好弹幕
            Projectile.friendly = false;
            Projectile.penetrate = -1;      // 无限穿透（碰到玩家也不消失）
            Projectile.timeLeft = 2;      //仅存在2帧（设置1帧时直接没了）
            Projectile.tileCollide = false; // 可穿越物块
            Projectile.ignoreWater = true;     //不受液体影响
            Projectile.aiStyle = -1;        // 不用原版 AI，全手写
        }

        public override void AI(){
            Projectile.rotation=Projectile.ai[0];
        }
        public override Color? GetAlpha(Color lightColor)
        {
            return Color.Gold; // 强制全亮，不受环境光影响
        }
    }
}