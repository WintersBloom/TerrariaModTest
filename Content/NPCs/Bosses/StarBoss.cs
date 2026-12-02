using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;    //生物图鉴相关
using Terraria.ID;
using Terraria.ModLoader;
using System;
using OurMod.Content.Projectiles;
using Terraria.Audio;   //用于音效相关

namespace OurMod.Content.NPCs.Bosses
{
    [AutoloadBossHead]  //自动加载血条
    public class StarBoss : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;       //Boss动画，后面数字为绘制的总帧数
        }
        public override void SetDefaults()
        {
            NPC.width=160;
            NPC.height=160;
            NPC.damage=100;
            NPC.defense=30;
            NPC.lifeMax=78888;
            NPC.HitSound=SoundID.NPCHit1;           //受击音效，这个之后再调
            NPC.DeathSound = SoundID.NPCDeath1;     //死亡音效，同上
            NPC.value = Item.buyPrice(gold: 10);    //掉落物的价值(虽然BOSS不掉钱，但某些地方可能提供参考)
            NPC.knockBackResist = 0f;       //不吃击退
            NPC.boss = true;
            NPC.noGravity = true;           //无视重力
            NPC.noTileCollide = true;       //无视墙体
            NPC.aiStyle = -1;         // -1 表示不使用任何原版 AI，全部由我们手写
            Music = MusicID.Boss1;      //设置BOSS战音乐，之后再选
            NPC.buffImmune[BuffID.Confused]=true;   //免疫困惑
        }
        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            NPC.lifeMax = (int)(NPC.lifeMax * 0.8f);
            NPC.damage = (int)(NPC.damage * 0.8f);
        }   //用于调整BOSS随难度变化的伤害与血量（原本是1x/2x/3x，改成了1x/1.6x/2.4x；不过传奇难度暂时未知，估计还是原倍率*0.8(也就是大师的1.78倍不变)）（星星弹幕不受影响，依旧2x/4x/6x）
        
        private Player target;
        private float Distance;
        private Vector2 Direction;
        private float MaxSpeed;
        private float Acceleration;

        public override void AI()
        {
            /*
            各ai数组（不随帧刷新的全局变量）预设记录值：
                ai[0]——计时器（结合速度亦可记距离）
                ai[1]——阶段判定
                ai[2]——行为状态判定
                ai[3]——锁定的玩家（因为是单人测试，这个暂时可以不用，但得留着）
                xai[4]——计时器2（可能需要用到）（弃置，因为根本不存在这个元素，ai和localAI的容量上限都只有4（索引0~3））（这个只能再往后扩展loacalAI[2]来替代了）
                localAI[0]——计数器（可能需要用到）
                localAI[1]——单独用于函数12的计时，计算脱战时间
                localAI[2]——计时器2（替代原本预设的错误ai[4]）
                localAI[3]——单独用于记录是否执行过disappear_appear
            */

            //索敌：
			NPC.TargetClosest(false);       // TargetClosest 会把最近的玩家写入 NPC.target；参数 false 表示不要让它自动转身
            target=Main.player[NPC.target];
            //这里先写把限速值、距离与方向（单位向量）的获取写了，后面函数会重复使用
            Distance=Vector2.Distance(NPC.Center,target.Center);
            Direction=Vector2.Normalize(target.Center-NPC.Center);
            MaxSpeed=(NPC.ai[1]==1)?10:12;
            Acceleration=(NPC.ai[1]==1)?0.4f:0.6f;
            //脱战：
            if (despawn_bool()){
                NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(20f, -20f), 0.15f);	    //以15%加速度（每帧靠拢15%，指数而非线性下降）将速度更改为右20、上20
			    NPC.EncourageDespawn(30);       //60帧后删除实体
                //退场提示暂时没写，之后再补
            }
            //阶段判定（以60%、15%血量为分界线判断阶段，转阶段分别设为1.5、2.5）：
            if(NPC.ai[1]<1) NPC.ai[1]=1f;     //初始化进入一阶段
            if(NPC.ai[2]==0f){    //常态判断阶段，这样就可以在不打断特殊行为的情况下重置计时器了
                if(NPC.ai[1]!=1.5f && NPC.ai[1]!=2.5f){
                    float phase=NPC.life>NPC.lifeMax*0.6f? 1f :(NPC.life>NPC.lifeMax*0.15f? 2f : 3f );
                    if(NPC.ai[1]==phase-1){    //防止阶段回溯和转阶段的判定错误（虽然这怪本来也没有回血机制）
                        NPC.ai[1]=phase-0.5f;
                        NPC.ai[0]=0f;    //转阶段重置计时器
                    }
                }
            }

            //————————————————常态的行为逻辑————————————————
            if(NPC.ai[2]==0f){
                //阶段一：
                if(NPC.ai[1]==1f){
                    NPC.rotation-=0.1f;     //顺时针自转
                    NPC.ai[0]++;
                    if(NPC.ai[0]%72==0) shoot_star();           //发射星星弹幕（每1.2s）
                    if(Distance<320 || Distance>640){
                        keep_distance();    //保持距离
                    }else{
                        diagonally_up();    //保持斜向上位置
                        //每3s判断一次是否进入特殊行为：
                        if(NPC.ai[0]%180==0f){
                            int RandNum=Main.rand.Next(100);    //生成0~99随机数
                            if(RandNum<50){
                                NPC.ai[2]=1f;    //行为状态改成冲撞rush(2,18,24)
                                NPC.ai[0]=0f;    //计时器重置
                            }else if(RandNum<80){
                                NPC.ai[2]=2f;    //旋转追击玩家chase()
                                NPC.ai[0]=0f;
                            }
                        }
                    }
                //转阶段1.5：
                }else if(NPC.ai[1]==1.5f){
                    if(NPC.velocity.Length()>0.2){
                        NPC.velocity-=Vector2.Normalize(NPC.velocity)*0.2f;
                        NPC.ai[0]=0f;
                    }else if(NPC.velocity.Length()>0){
                        NPC.velocity=Vector2.Zero;
                        NPC.ai[0]=0f;
                    }else{
                        if(NPC.ai[0]<30){
                            NPC.ai[0]++;
                        }else{
                            NPC.ai[0]=0f;
                            NPC.ai[1]=2;
                        }
                    }
                //阶段二：
                }else if(NPC.ai[1]==2f){
                    NPC.rotation-=0.1f;
                    NPC.ai[0]++;
                    if(NPC.ai[0]%48==0) shoot_star();           //发射星星弹幕（每0.8s）
                    if(Distance<320 || Distance>640){
                        keep_distance();        //保持距离
                    }else{
                        revolution(0.02f, 480f);      //公转
                        if(NPC.ai[0]%180==0f){
                            int RandNum=Main.rand.Next(100);
                            if(RandNum<40){
                                NPC.ai[2]=1;    //冲撞rush(3,12,24)
                                NPC.ai[0]=0f;
                            }else if(RandNum<75){
                                NPC.ai[2]=3;    //留下星星place_star()
                                NPC.ai[0]=0f;
                            }
                        }
                    }
                //转阶段2.5：
                }else if(NPC.ai[1]==2.5f){
                    NPC.dontTakeDamage=true;    //添加无敌
                    NPC.velocity=Vector2.Zero;     //速度清零
                    if(NPC.localAI[3]==0){
                        NPC.ai[2]=4;    //渐隐渐显disappear_appear()，用localAI[3]来记录是否执行过
                    }
                    else{
                        NPC.ai[0]++;
                        if(NPC.ai[0]<=30f){
                            NPC.rotation+=NPC.ai[0]/1000f;
                        }else{
                            NPC.ai[1]=3f;
                            NPC.ai[0]=0f;
                            NPC.localAI[0]=0f;
                            NPC.dontTakeDamage=false;   //移除无敌
                        }
                    }
                //三阶段：
                }else if(NPC.ai[1]==3f){
                    NPC.ai[0]++;
                    NPC.rotation+=0.03f;
                    if(NPC.ai[0]%6==0f){
                        shoot_star_4(NPC.ai[0]*0.03f+0.56f);   //每6帧发射一轮星星弹幕（本来已经转过的角度是0.45，但因为星星弹幕出去的过程需要时间，要对齐就必须加一点角度）
                    }
                }
            //————————————————下列是执行特殊行为的判断————————————————
            }else if(NPC.ai[2]==1){
                if(NPC.ai[1]==1) rush(2,18,24);
                else rush(3,12,30);
            }else if(NPC.ai[2]==2){
                chase();
            }else if(NPC.ai[2]==3){
                place_star();
            }else if(NPC.ai[2]==4){
                disappear_appear();
            }else NPC.ai[2]=0;      //虽然应该是不会出现NPC.ai[2]变成别的值的情况吧，单纯强迫症犯了再写个尾巴，顺带防一下
        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            // 设置怪物图鉴的分类（比如是 Boss 还是普通怪）
            bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[] {
                BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface, // 在地表和洞穴出现（只是图鉴里这样写），最后的"Surface"决定环境，若要多环境需要把这行都再写一遍
            });
        }
        public override void OnKill()
        {
            //死亡行为（掉落物、提示等），这个暂时不写，应该没什么影响（。（系统好像有默认自带的被打败提示）
        }
        public override void DrawEffects(ref Color drawColor)
        {
            drawColor = Color.White; // 强制全亮，无视环境光
        }   //自发光

        //————————————————函数部分就放到最后————————————————
        private bool despawn_bool(){
            if(!target.active || target.dead){
                NPC.localAI[1]++;
                if(NPC.localAI[1]>=120){
                    NPC.localAI[1]=0;
                    return true;
                }else return false;
            }else if(Distance>2560){
                NPC.localAI[1]++;
                if(NPC.localAI[1]>=240){
                    NPC.localAI[1]=0;
                    return true;
                }else return false;
            }else{
                NPC.localAI[1]=0;
                return false;
            }
        }
        private void keep_distance(){
            Vector2 RealDirection=(Distance>640)?Direction:-Direction;  //调用函数前就判断了距离如果不大于800则必定小于480，因此能直接用三元运算符判定
            NPC.velocity+=RealDirection*Acceleration;
            if(NPC.velocity.Length()>MaxSpeed) NPC.velocity=Vector2.Normalize(NPC.velocity)*MaxSpeed;   //限速
        }
        private void diagonally_up(){
            Vector2 TargetPosition=target.Center+new Vector2(((NPC.Center.X > target.Center.X)?640f:-640f)*0.7071f,-640f*0.7071f);     //判断左右，然后设定目标点位置
            Vector2 TempDirection=Vector2.Normalize(TargetPosition-NPC.Center);     //方向（单位向量）
            NPC.velocity+=TempDirection*Acceleration;
            if(NPC.velocity.Length()>MaxSpeed) NPC.velocity=Vector2.Normalize(NPC.velocity)*MaxSpeed;   //限速
        }
        private void shoot_star(){
            SoundEngine.PlaySound(SoundID.Item9,NPC.Center);    //播放原版星怒的星星音效
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),     //弹幕生成来源
                NPC.Center,     //初始位置
                Direction*32f,      //速度（矢量）
                ModContent.ProjectileType<StarBossStar>(),
                40,    //伤害
                2f,     //击退力
                Main.myPlayer   //弹幕的所有者，代表“哪个客户端拥有这个弹幕”。Main.myPlayer在当前客户端始终指向本地玩家（便于单人测试，但多人游戏可能需要更改）
            );
        }
        private Vector2 RushDirection;      //用于储存冲撞的方向
        private static readonly SoundStyle RushSound = new SoundStyle("OurMod/Content/DustsAndSounds/EoC_Expert_Roar"); //下载的原版克苏鲁二阶段冲刺音效，因为不知道内置的名字是什么（
        private void rush(int times, float DelayTime, float RushVelocity){
            NPC.ai[0]++;
            NPC.rotation-=0.2f;
            if(NPC.localAI[0]<times){
                if(NPC.ai[0]%DelayTime==0){
                    if(NPC.localAI[2]==0) {
                        RushDirection=Direction;     //确定冲撞方向
                        SoundEngine.PlaySound(RushSound,NPC.Center);    //播放音效
                    }
                    NPC.velocity=RushDirection*RushVelocity;
                    NPC.ai[0]--;    //与最初的++平衡，停止计时，这样就可以只用于计算前摇的时间
                    NPC.localAI[2]++;   //localAI[2]用来计算单次冲撞的距离，每次冲撞结束重置
                    if(NPC.localAI[2]*RushVelocity>=960){
                        NPC.ai[0]++;    //ai[0]继续走动，跳出高速冲撞过程
                        NPC.localAI[2]=0;
                        NPC.localAI[0]++;
                        NPC.velocity=Vector2.Zero;
                    }
                }
            }else{
                NPC.ai[0]=0f;    //重置计时器
                NPC.ai[2]=0;    //重置行为状态为常态
                NPC.localAI[0]=0;
                NPC.localAI[2]=0;
            }
        }
        private void chase(){
            NPC.rotation-=0.3f;
            if(NPC.ai[0]==0) NPC.localAI[0]=Main.rand.Next(300,481);   //先随机数决定旋转用时，本地AI数组储存
            if(NPC.ai[0]<NPC.localAI[0]){
                NPC.ai[0]++;
                if(Distance<32 && Vector2.Normalize(NPC.velocity)==Direction) NPC.velocity-=Direction*0.7f;     //完全与玩家重合前减速，以使重合时不至于冲出太远
                else NPC.velocity+=Direction*0.35f;      //旋转追击的加速度设为0.8（太小转向太慢没威胁，太大就没法绕圈了）
                if(NPC.velocity.Length()>11) NPC.velocity=Vector2.Normalize(NPC.velocity)*11;   //限速
            }else{
                NPC.ai[2]=0f;
                NPC.ai[0]=0f;
                NPC.localAI[0]=0f;
            }
            //因为一阶段难度太低，因此为转圈躲法这里加点难度：追击时往后释放慢速星星射弹
            if(NPC.ai[0]%20==0){
                SoundEngine.PlaySound(SoundID.Item9,NPC.Center);    //播放原版星怒的星星音效
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),     //弹幕生成来源
                    NPC.Center,     //初始位置
                    -Direction*1f,      //向后慢速运动
                    ModContent.ProjectileType<StarBossStar>(),
                    40,    //伤害
                    2f,     //击退力
                    Main.myPlayer
                );
            }
        }
        private void revolution(float AngularVelocity, float RevolutionRadius){
            float TempAngle=(float)Math.Atan2(NPC.Center.Y-target.Center.Y,NPC.Center.X-target.Center.X);    //通过反正切函数计算当前角度
            Vector2 TargetPosition=target.Center+new Vector2((float)Math.Cos(TempAngle-AngularVelocity), (float)Math.Sin(TempAngle-AngularVelocity))*RevolutionRadius;    //确立目标点；Math函数生成的三角函数值是double类型因此需要float转化
            Vector2 TempDirection=Vector2.Normalize(TargetPosition-NPC.Center);     //方向（单位向量）
            NPC.velocity=TempDirection*AngularVelocity*RevolutionRadius;     //不要加速度了直接设速度，限速也跟着不需要了（虽然这可能导致玩家使用混沌杖之类的时候锐角拐弯）（距离调近了点，之前太远了）
        }
        private int[] star_indice=new int[7];   //自定义跨帧保存数组，用于储存play_star函数中放置的七颗星星的位置
        private Vector2 star_direction;     //用于在循环中储存每颗星星锁定的方向
        private void place_star(){
            NPC.rotation-=0.1f;
            NPC.ai[0]++;
            if(NPC.ai[0]<=136){
                revolution(0.1f,560f);
                if(NPC.ai[0]%19==0){
                    SoundEngine.PlaySound(SoundID.Item9,NPC.Center);    //播放原版星怒的星星音效
                    star_indice[(int)(NPC.ai[0]/19)-1]=Projectile.NewProjectile(     //Projectile.NewProjectile()函数返回的是弹幕索引（整数）
                        NPC.GetSource_FromAI(),
                        NPC.Center,
                        Vector2.Zero,   //0速度
                        ModContent.ProjectileType<StarBossStar>(),
                        0,
                        0f,
                        Main.myPlayer
                    );
                }
            }else if(NPC.ai[0]<=166){
                if(NPC.ai[0]<=146) NPC.velocity=-Direction*8;   //BOSS本体略微远离
                else NPC.velocity=Vector2.Zero;      //BOSS本体短时间不动
                foreach(int i in star_indice){
                    Projectile p=Main.projectile[i];
                    Vector2 StarWarning=Vector2.Normalize(target.Center-p.Center);  //获取星星到玩家的方向
                    star_warning(p.Center,StarWarning);     //代入参数绘制预警线（这里每帧都会调用，也就是预警线追随玩家）
                }
            }else{
                foreach (int idx in star_indice){
                    Projectile p=Main.projectile[idx];        //Main.projectile储存的所有弹幕，这里导入索引就是刚才储存的星星弹幕
                    if(p.active && p.type==ModContent.ProjectileType<StarBossStar>()){     //验证弹幕是否仍有效
                        p.damage=40;
                        star_direction=Vector2.Normalize(target.Center-p.Center);
                        p.velocity=star_direction*32f;
                    }
                }
                NPC.ai[0]=0f;
                NPC.ai[2]=0f;
                Array.Clear(star_indice, 0, star_indice.Length);  //把保留的弹幕索引均设为0，参数分别表示：目标数组，目标值，设置前多少位（这里用数组长度就是全部）
            }
        }
        //这是上面place_star()需要用到的预警线函数
        private void star_warning(Vector2 StarCenter,Vector2 StarDirection){
            float StarWarningRotation=StarDirection.ToRotation();   //把方向转化成角度，预警线的方向需要用到
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                StarCenter+StarDirection*1280,  //贴图总长度2560，中心位置1280
                Vector2.Zero,
                ModContent.ProjectileType<StarWarning>(),
                0,
                0f,
                Main.myPlayer,
                StarWarningRotation     //这个位置对应的是弹幕的ai[0]，用于传参
            );
        }
        private void disappear_appear(){
            NPC.ai[0]++;
            if(NPC.ai[0]<=51){
                NPC.alpha+=5;      //alpha为透明度，最大为5*51=255，每帧改动5，刚好渐隐和渐显过程就是102帧（不过中间有1帧拿去改位置和角度了，就103帧）
            }
            else if(NPC.ai[0]==52){
                NPC.Center=target.Center + new Vector2(0f,-480f);
                NPC.rotation=0;
            }else if(NPC.ai[0]<=103){
                NPC.alpha-=5;
            }else{
                NPC.ai[2]=0;        //回到转阶段
                NPC.localAI[3]=1;       //记录已使用过该函数，防止重复消失出现
                NPC.ai[0]=0f;
            }
        }
        private void shoot_star_4(float BossAngle){
            float[] BaseAngle=new float[]{1*MathHelper.PiOver4,3*MathHelper.PiOver4,5*MathHelper.PiOver4,7*MathHelper.PiOver4};    //四个弹幕相对BOSS的角度
            foreach (float i in BaseAngle){
                Vector2 StarDirection=new Vector2((float)Math.Cos(i+BossAngle), (float)Math.Sin(i+BossAngle));      //确定弹幕方向（单位向量）
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center+StarDirection*40,
                    StarDirection*10f,
                    ModContent.ProjectileType<StarBossStar>(),
                    60,    //伤害（会随难度变化，但数值不太对）
                    2f,     //击退力
                    Main.myPlayer
                );
            }
        }
    }
}


/*
后续更新建议：
    1.优化数值、动画、音效等；
    （已做）2.是否执行特殊行动的判定没有判断范围内是否有索敌，应改成索敌超出范围就仅能追击（即仅执行keep_distance()）（修改思路：各行为和计时器前面加个if判定就行了，否就只执行距离函数，是就正常执行）；
    （已添加免疫困惑）3.添加免疫的负面效果；
    （已做）4.place_star()记得加预警线（现在玩下来感觉能不能躲真就纯运气）；
    （已修复）5.本体伤害太低（这个已改），弹幕伤害太高（弹幕伤害与实际设置的完全不符，需要查明）（星星弹幕伤害问题也暂时没查明，先改数值测了）。
测试发现bug：
    （已修复，原因是射弹伤害倍率2x/4x/6x，而非本体是1x/2x/3x）1.上面第5条（星星弹幕伤害问题）；
    （已修正，原因是单位换算错误，速度减半就行了）2.二阶段常态速度过快（keep_distance最大速度16，revolution恒定16.8（算下来最多不过60多迈），这能追天界星盘的80+迈速度（实测就是和天界星盘速度几乎一致））（新进展：一阶段也能追上，那就刷keep_distance()的问题了）；
    3.玩家死亡不脱战，只有距离判定的脱战有效
    （已修复）4.一阶段经常原地不动，而不是拉开距离或保持在玩家斜上方（然而因为一直吐星星，真近战还是很危险）
    2.5:速度并非直接减半就行，不知道到底怎么换算，只能自己慢慢测慢慢改了
*/


/*
记录一下观察到的星星射弹伤害（一、二阶段设置的40伤害）（防御力为专家82/大师86）（碰撞伤害测出来没问题就是2x/3x倍率）：
    专家：浮动70~110，平均约90，期望值2*40-60=20；
    大师：浮动140~200，平均约170，期望值3*40-86=34；
可尝试多次改动设定射弹伤害值与本体值来查找规律：
|  设定射弹伤害/BOSS本体伤害  |  专家  |  大师  |（/后后面期望伤害）
|           40/80            | 96/20 | 146/60 |
|           40/60            | 98/20 | 155/60 |
|           60/80            |178/60 | 268/94 |
|           60/40            |182/60 | 274/94 |     //到这里就能看出和本体伤害无关了（而且这里大师难度射弹伤害226~322，远大于15%浮动，其他数据也基本是浮动特别大）
|           30/80            | 58/1  |  94/4  |
根据数据可以大致发现 实际射弹伤害=设定伤害*难度系数*2

又让AI搜索确认一遍，确实是再多乘了2，这下算是解决弹幕伤害问题了
*/