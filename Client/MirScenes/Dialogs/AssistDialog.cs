using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    //辅助面板 - 五页签独立窗口(默认 Ctrl+W 开关)
    //窗口底图: Prguse 205 (454x302); 页签按钮: Prguse 242(常态)/243(选中)
    //页签: 基本设置 / 职业设置 / 保护设置(物品视图A) / 技能设置 / 物品设置(视图B, 再点一次标签循环切回视图A)
    //按页懒创建: 首次呼出只建基本页, 切换到某页时才创建该页控件(避免80控件齐创卡顿, 无需预热)
    public sealed class AssistDialog : MirImageControl
    {
        //按键设置/帮助页复用的功能描述
        public static string PanelDescription
        {
            get { return "辅助面板 开/关 (自动喝药/自动技能/练功/物品过滤)"; }
        }

        private static string L(string zh, string en)
        {
            return zh; //本面板固定中文
        }

        public const int PAGE_BASE = 0, PAGE_CLASS = 1, PAGE_PROTECT = 2, PAGE_SKILL = 3, PAGE_ITEM = 4;

        private MirButton[] TabPageButton;
        private MirLabel[] TabPageLabels;
        private static string[] GetPages()
        {
            return new[] { L("基本设置", "Base"), L("职业设置", "Class"), L("保护设置", "Protect"), L("技能设置", "Skills"), L("物品设置", "Items") };
        }

        //=========== 基本页 ===========
        public MirCheckBox CheckBoxSkillMode, CheckBoxSkillBar, CheckBoxEffect, CheckBoxDropView, CheckBoxNameView, CheckBoxHPView;
        public MirCheckBox CheckBoxMonsterName, CheckBoxHideDead, CheckBoxShowDamage;
        public MirCheckBox CheckBoxNewMove, CheckBoxFreeShift, CheckBoxShowLevel, CheckBoxShowTransform, CheckBoxShowGuildName;
        public MirCheckBox CheckBoxShowHeal, CheckBoxDropNotice, CheckBoxShowPing, CheckBoxShowHealth;
        public MirCheckBox CheckBoxTargetDead, CheckBoxExpGain, CheckBoxWeather, CheckBoxElements, CheckBoxShowGroupInfo;
        public MirCheckBox CheckBoxAllowObserve, CheckBoxWindowed, CheckBoxBorderless, CheckBoxAutoLogin;
        private MirImageControl SoundTrack, SoundKnob, MusicTrack, MusicKnob;

        //=========== 职业页 ===========
        private MirCheckBox[] CheckBoxNoBuffPH;
        private MirDropDownBox[] DropNoBuffA_PH, DropNoBuffB_PH;
        private MirLabel LabelSingleSpell, LabelGroupSpell, LabelMonsterCount, LabelTrainMs;
        private MirDropDownBox DropSingleSpell_PH, DropGroupSpell_PH;
        private MirTextBox TextMonsterCount_PH;
        public MirCheckBox CheckBoxAutoTrain;
        public MirDropDownBox DropTrainSpell;
        public MirTextBox TextTrainInterval;

        //=========== 技能页 ===========
        public MirCheckBox CheckBoxSmartFire, CheckBoxTwinDrake, CheckBoxBloodDragon, CheckBoxSmartSheild, CheckBoxHiding, CheckBoxUltimate;
        public MirCheckBox CheckBoxSmartHaste, CheckBoxSmartLightBody, CheckBoxSmartSwiftFeet, CheckBoxSmartMoonLight, CheckBoxProtectionField, CheckBoxImmortalSkin;
        public MirCheckBox CheckBoxHeavenlySecrets, CheckBoxEnergyShield, CheckBoxCounterAttack, CheckBoxHealing, CheckBoxSmartDaMo, CheckBoxChangePoison;
        public MirCheckBox CheckBoxSmartYiJinJin, CheckBoxSmartConcentration, CheckBoxSlashingBurst, CheckBoxFlashDash, CheckBoxXiangLongGunFa, CheckBoxSpaceThrusting;

        //=========== 物品A页(保护V2) ===========
        public MirCheckBox[] CheckBoxProtectRow;
        public MirLabel[] LabelProtectRow;
        private MirLabel[] LabelProtectHead;
        public MirTextBox[] TextProtectPercent, TextProtectCooldown;
        public MirTextBox TextHuntDelay_PH;
        public MirCheckBox CheckBoxAutoHunt_PH;

        //=========== 物品B页(物品表格) ===========
        public MirCheckBox CheckBoxAutoPick;
        private MirLabel LabelHeadName, LabelHeadShow, LabelHeadPick;
        private const int FilterRows = 10;
        private MirLabel[] FilterNameLabel;
        private MirCheckBox[] FilterShowCheck, FilterPickCheck;
        private string[] FilterRowNames = new string[FilterRows];
        private MirButton FilterUpButton, FilterDownButton, FilterScrollBar;
        private MirLabel FilterPosLabel;
        private MirLabel LabelSearch, LabelSearchResult;
        private MirButton ButtonSearch;
        public MirTextBox TextSearch;

        //=========== 通用 ===========
        private bool Updating;
        private int CurrentPage = PAGE_BASE;
        private int FilterScroll = 0;
        private readonly bool[] PageCreated = new bool[5]; //按页懒创建标记
        private readonly List<MirControl>[] PageControls = new List<MirControl>[]
        {
            new List<MirControl>(), new List<MirControl>(), new List<MirControl>(), new List<MirControl>(), new List<MirControl>()
        };
        //竖滚动条几何(滑块8x14, 箭头12x6)
        private const int ScrollX = 308, ScrollTopY = 102, ScrollKnobH = 14, ScrollBottomY = 232;

        public MirButton CloseButton;

        public AssistDialog()
        {
            //Prguse 205 窗口底图(454x302)
            Index = 205;
            Library = Libraries.Prguse;
            Movable = true;
            Sort = true;
            Opacity = 1F;
            Size = new Size(454, 302);
            Location = new Point((Settings.ScreenWidth - 454) / 2, (Settings.ScreenHeight - 302) / 2);

            MirLabel TitleLabel = new MirLabel
            {
                AutoSize = true,
                NotControl = true,
                Location = new Point(14, 6),
                Parent = this,
                Text = L("辅助设置", "Assist"),
                ForeColour = Color.FromArgb(255, 255, 225, 130),
            };

            CloseButton = new MirButton
            {
                Index = 360,
                HoverIndex = 361,
                Library = Libraries.Prguse2,
                Location = new Point(Size.Width - 24, 3),
                Parent = this,
                Sound = SoundList.ButtonA,
                PressedIndex = 362,
            };
            CloseButton.Click += (o, e) => Hide();

            //页签(5个): Prguse 242常态/243选中(切换由SwitchTab改Index), 文字用独立label叠放(小字号居中, 不拦截鼠标)
            string[] pages = GetPages();
            TabPageButton = new MirButton[pages.Length];
            TabPageLabels = new MirLabel[pages.Length];
            for (int i = 0; i < TabPageButton.Length; ++i)
            {
                int j = i;
                Point tabPos = new Point(16 + i * 86, 24);
                TabPageButton[i] = new MirButton
                {
                    Index = 242,
                    HoverIndex = 242,
                    PressedIndex = 242,
                    Library = Libraries.Prguse,
                    Parent = this,
                    Location = tabPos,
                    Size = new Size(64, 25),
                    Sound = SoundList.ButtonA,
                };
                TabPageButton[i].Click += (o, e) => TabClick(j);

                TabPageLabels[i] = new MirLabel
                {
                    AutoSize = false,
                    NotControl = true,
                    Parent = this,
                    Location = tabPos,
                    Size = new Size(64, 25),
                    Text = pages[i],
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 7F),
                    ForeColour = Color.FromArgb(255, 255, 235, 150),
                };
            }

            SwitchTab(PAGE_BASE); //首次只创建基本页
        }

        //============ 各页创建(懒加载: 首次切换到该页时调用) ============
        private void CreateBasePage()
        {
            if (PageCreated[PAGE_BASE]) return;
            PageCreated[PAGE_BASE] = true;

            //左列 x=14
            CheckBoxSkillMode = CreateOptionCheckBox(PAGE_BASE, new Point(14, 54), L("技能模式", "Skill Mode"),
                L("开启=按~施放技能, 关闭=按Ctrl施放", "Cast spells with ~ or Ctrl"));
            CheckBoxSkillMode.Click += (o, e) =>
            {
                Settings.SkillMode = CheckBoxSkillMode.Checked;
                GameScene.Scene?.OptionDialog?.ToggleSkillButtons(!Settings.SkillMode);
                SaveNow();
            };

            CheckBoxSkillBar = CreateOptionCheckBox(PAGE_BASE, new Point(14, 76), L("技能条栏", "Skill Bar"),
                L("显示技能快捷条", "Show skill bars"));
            CheckBoxSkillBar.Click += (o, e) => { Settings.SkillBar = CheckBoxSkillBar.Checked; SaveNow(); };

            CheckBoxEffect = CreateOptionCheckBox(PAGE_BASE, new Point(14, 98), L("游戏特效", "Effects"),
                L("魔法/地图粒子特效总开关", "Master switch for visual effects"));
            CheckBoxEffect.Click += (o, e) => { Settings.Effect = CheckBoxEffect.Checked; SaveNow(); };

            CheckBoxDropView = CreateOptionCheckBox(PAGE_BASE, new Point(14, 120), L("物品显名", "Drop Names"),
                L("地面物品名称常显", "Always show ground item names"));
            CheckBoxDropView.Click += (o, e) =>
            {
                Settings.DropView = CheckBoxDropView.Checked;
                GameScene.DropViewTime = CheckBoxDropView.Checked ? CMain.Time + 1000 : 0; //诊断: 强制刷新一秒, 方便肉眼确认
                Diag("物品显名 = " + CheckBoxDropView.Checked);
                SaveNow();
            };

            CheckBoxNameView = CreateOptionCheckBox(PAGE_BASE, new Point(14, 142), L("人物显名", "Char Names"),
                L("人物/怪物名字常显", "Always show character names"));
            CheckBoxNameView.Click += (o, e) => { Settings.NameView = CheckBoxNameView.Checked; SaveNow(); };

            CheckBoxMonsterName = CreateOptionCheckBox(PAGE_BASE, new Point(14, 164), L("怪物显名", "Mob Names"),
                L("显示怪物名称", "Show monster names"));
            CheckBoxMonsterName.Click += (o, e) => { AssistSettings.ShowMonsterName = CheckBoxMonsterName.Checked; SaveNow(); };

            CheckBoxHPView = CreateOptionCheckBox(PAGE_BASE, new Point(14, 186), L("HP/MP模式", "HP/MP Mode"),
                L("底栏数字式HP/MP显示", "Numeric HP/MP display"));
            CheckBoxHPView.Click += (o, e) => { Settings.HPView = CheckBoxHPView.Checked; SaveNow(); };

            CheckBoxHideDead = CreateOptionCheckBox(PAGE_BASE, new Point(14, 208), L("隐藏尸体", "Hide Dead"),
                L("隐藏地图上的怪物尸体", "Hide monster corpses"));
            CheckBoxHideDead.Click += (o, e) => { AssistSettings.HideDead = CheckBoxHideDead.Checked; SaveNow(); };

            CheckBoxShowDamage = CreateOptionCheckBox(PAGE_BASE, new Point(14, 230), L("数字飘血", "Damage"),
                L("显示伤害数字", "Show damage numbers"));
            CheckBoxShowDamage.Click += (o, e) => { AssistSettings.ShowDamage = CheckBoxShowDamage.Checked; SaveNow(); };

            //中列 x=162
            CheckBoxNewMove = CreateOptionCheckBox(PAGE_BASE, new Point(162, 54), L("平滑移动", "New Move"),
                L("新移动模式(右键移动手感)", "New movement style"));
            CheckBoxNewMove.Click += (o, e) => { Settings.NewMove = CheckBoxNewMove.Checked; SaveNow(); };

            CheckBoxFreeShift = CreateOptionCheckBox(PAGE_BASE, new Point(162, 76), L("免Shift", "Free Shift"),
                L("无需按住Shift即可攻击玩家/带保护名目标(慎开)", "Attack players without holding Shift"));
            CheckBoxFreeShift.Click += (o, e) => { AssistSettings.FreeShift = CheckBoxFreeShift.Checked; SaveNow(); };

            CheckBoxShowLevel = CreateOptionCheckBox(PAGE_BASE, new Point(162, 98), L("显示等级", "Level"),
                L("玩家名牌上显示等级", "Show level on name plates"));
            CheckBoxShowLevel.Click += (o, e) => { AssistSettings.ShowLevel = CheckBoxShowLevel.Checked; SaveNow(); };

            CheckBoxShowTransform = CreateOptionCheckBox(PAGE_BASE, new Point(162, 120), L("显示时装", "Outfit"),
                L("显示玩家变身/时装外形(关闭则显示本体)", "Show transform outfits"));
            CheckBoxShowTransform.Click += (o, e) => { AssistSettings.ShowTransform = CheckBoxShowTransform.Checked; if (GameScene.User != null) GameScene.User.SetLibraries(); SaveNow(); };

            CheckBoxShowGuildName = CreateOptionCheckBox(PAGE_BASE, new Point(162, 142), L("显示门派名称", "Guild"),
                L("玩家名牌上显示公会名", "Show guild names"));
            CheckBoxShowGuildName.Click += (o, e) => { AssistSettings.ShowGuildName = CheckBoxShowGuildName.Checked; SaveNow(); };

            CheckBoxShowHeal = CreateOptionCheckBox(PAGE_BASE, new Point(162, 164), L("显示恢复", "Heal"),
                L("显示恢复数字", "Show heal numbers"));
            CheckBoxShowHeal.Click += (o, e) => { AssistSettings.ShowHeal = CheckBoxShowHeal.Checked; SaveNow(); };

            CheckBoxDropNotice = CreateOptionCheckBox(PAGE_BASE, new Point(162, 186), L("掉落通知", "Drop Notice"),
                L("显示系统掉落提示信息", "Show drop notifications"));
            CheckBoxDropNotice.Click += (o, e) => { AssistSettings.HideSystem2 = !CheckBoxDropNotice.Checked; SaveNow(); };

            CheckBoxShowPing = CreateOptionCheckBox(PAGE_BASE, new Point(162, 208), L("显示Ping", "Ping"),
                L("主界面显示网络延迟", "Show network ping"));
            CheckBoxShowPing.Click += (o, e) => { AssistSettings.ShowPing = CheckBoxShowPing.Checked; SaveNow(); };

            CheckBoxShowHealth = CreateOptionCheckBox(PAGE_BASE, new Point(162, 230), L("显示血量", "Health"),
                L("名牌上显示血量条", "Show health bars"));
            CheckBoxShowHealth.Click += (o, e) => { AssistSettings.ShowHealth = CheckBoxShowHealth.Checked; SaveNow(); };

            //右列 x=310
            CheckBoxTargetDead = CreateOptionCheckBox(PAGE_BASE, new Point(310, 54), L("尸体可选", "Corpse Select"),
                L("允许点击选中尸体目标(复活术等)", "Allow selecting dead targets"));
            CheckBoxTargetDead.Click += (o, e) => { Settings.TargetDead = CheckBoxTargetDead.Checked; SaveNow(); };

            CheckBoxExpGain = CreateOptionCheckBox(PAGE_BASE, new Point(310, 76), L("经验提示", "Exp Notice"),
                L("聊天栏显示获得经验", "Show exp gain messages"));
            CheckBoxExpGain.Click += (o, e) => { AssistSettings.ShowExpGain = CheckBoxExpGain.Checked; SaveNow(); };

            CheckBoxWeather = CreateOptionCheckBox(PAGE_BASE, new Point(310, 98), L("开启天气", "Weather"),
                L("天气特效(雨/雪/雾)", "Weather effects"));
            CheckBoxWeather.Click += (o, e) =>
            {
                AssistSettings.EnableWeather = CheckBoxWeather.Checked;
                GameScene.Scene?.MapControl?.UpdateWeather();
                SaveNow();
            };

            CheckBoxElements = CreateOptionCheckBox(PAGE_BASE, new Point(310, 120), L("显示元素", "Elements"),
                L("显示弓手元素球", "Show elemental orbs"));
            CheckBoxElements.Click += (o, e) => { AssistSettings.ShowElements = CheckBoxElements.Checked; SaveNow(); };

            CheckBoxShowGroupInfo = CreateOptionCheckBox(PAGE_BASE, new Point(310, 142), L("显示组队信息", "Group Info"),
                L("显示组队血条面板(Ctrl+P)", "Show group health panel"));
            CheckBoxShowGroupInfo.Click += (o, e) =>
            {
                AssistSettings.ShowGroupInfo = CheckBoxShowGroupInfo.Checked;
                GameScene.Scene?.GroupHealthDialog?.UpdateVisibility();
                SaveNow();
            };

            CheckBoxAllowObserve = CreateOptionCheckBox(PAGE_BASE, new Point(310, 164), L("允许观察", "Allow Observe"),
                L("允许他人查看装备(@ALLOWOBSERVE)", "Allow others to inspect equipment"));
            CheckBoxAllowObserve.Click += (o, e) =>
            {
                Network.Enqueue(new C.Chat { Message = "@ALLOWOBSERVE" });
                SaveNow();
            };

            CheckBoxWindowed = CreateOptionCheckBox(PAGE_BASE, new Point(310, 186), L("窗口化", "Windowed"),
                L("窗口模式运行(取消则全屏)", "Run in windowed mode"));
            CheckBoxWindowed.Click += (o, e) =>
            {
                Settings.FullScreen = !CheckBoxWindowed.Checked;
                ApplyWindowMode();
                SaveNow();
            };

            CheckBoxBorderless = CreateOptionCheckBox(PAGE_BASE, new Point(310, 208), L("无边框", "Borderless"),
                L("窗口去掉边框", "Borderless window"));
            CheckBoxBorderless.Click += (o, e) =>
            {
                Settings.Borderless = CheckBoxBorderless.Checked;
                ApplyWindowMode();
                SaveNow();
            };

            CheckBoxAutoLogin = CreateOptionCheckBox(PAGE_BASE, new Point(310, 230), L("自动上号", "Auto Login"),
                L("启动后用记住的账号自动登录", "Auto login with saved account"));
            CheckBoxAutoLogin.Click += (o, e) => { Settings.AutoLogin = CheckBoxAutoLogin.Checked; SaveNow(); };

            //音量区(横排一行左对齐: 声音音量[条] 音乐音量[条])
            MirLabel labelSound = new MirLabel { AutoSize = true, Parent = this, Location = new Point(14, 262), Text = L("声音音量", "Sound") };
            PageControls[PAGE_BASE].Add(labelSound);
            SoundTrack = CreateVolumeBar(new Point(72, 258), false);

            MirLabel labelMusic = new MirLabel { AutoSize = true, Parent = this, Location = new Point(160, 262), Text = L("音乐音量", "Music") };
            PageControls[PAGE_BASE].Add(labelMusic);
            MusicTrack = CreateVolumeBar(new Point(218, 258), true);
        }

        private void CreateClassPage()
        {
            if (PageCreated[PAGE_CLASS]) return;
            PageCreated[PAGE_CLASS] = true;

            //占位: 无Buff三行(挂机轮换配置, 挂机开放前不接逻辑)
            CheckBoxNoBuffPH = new MirCheckBox[3];
            DropNoBuffA_PH = new MirDropDownBox[3];
            DropNoBuffB_PH = new MirDropDownBox[3];
            for (int i = 0; i < 3; i++)
            {
                int y = 54 + i * 24;
                CheckBoxNoBuffPH[i] = CreateOptionCheckBox(PAGE_CLASS, new Point(14, y), L("无Buff", "No Buff"),
                    L("挂机开放后生效(占位)", "Placeholder for auto-hunt"));
                CheckBoxNoBuffPH[i].Enabled = false;

                DropNoBuffA_PH[i] = CreatePHDropDown(PAGE_CLASS, new Point(96, y - 2), 104, "None");
                DropNoBuffB_PH[i] = CreatePHDropDown(PAGE_CLASS, new Point(208, y - 2), 150, "使用技能");
            }

            LabelSingleSpell = new MirLabel { AutoSize = true, Parent = this, Location = new Point(14, 130), Text = L("单体技能", "Single Target") };
            PageControls[PAGE_CLASS].Add(LabelSingleSpell);
            DropSingleSpell_PH = CreatePHDropDown(PAGE_CLASS, new Point(96, 128), 140, "");

            LabelGroupSpell = new MirLabel { AutoSize = true, Parent = this, Location = new Point(14, 156), Text = L("群体技能", "AoE") };
            PageControls[PAGE_CLASS].Add(LabelGroupSpell);
            DropGroupSpell_PH = CreatePHDropDown(PAGE_CLASS, new Point(96, 154), 140, "");

            LabelMonsterCount = new MirLabel { AutoSize = true, Parent = this, Location = new Point(248, 156), Text = L("怪物数量", "Mob Count") };
            PageControls[PAGE_CLASS].Add(LabelMonsterCount);
            TextMonsterCount_PH = new MirTextBox { Parent = this, Location = new Point(318, 154), Size = new Size(32, 16), MaxLength = 3, CanLoseFocus = true, Font = new Font(Settings.FontName, 8F), Text = "3", Enabled = false };
            PageControls[PAGE_CLASS].Add(TextMonsterCount_PH);

            //自动练功(实现)
            CheckBoxAutoTrain = CreateOptionCheckBox(PAGE_CLASS, new Point(14, 196), L("自动练功", "Auto Train"),
                L("循环施放所选技能练熟练度(攻击型技能需先锁定目标)", "Repeatedly cast selected skill to train it"));
            CheckBoxAutoTrain.Click += (o, e) => { AssistSettings.AutoTrain = CheckBoxAutoTrain.Checked; SaveNow(); };

            DropTrainSpell = new MirDropDownBox
            {
                Parent = this,
                Location = new Point(96, 194),
                Size = new Size(140, 16),
                Enabled = true,
            };
            DropTrainSpell.ValueChanged += (o, e) =>
            {
                if (Updating) return;
                if (DropTrainSpell._WantedIndex >= 0 && DropTrainSpell._WantedIndex < DropTrainSpell.Items.Count)
                {
                    DropTrainSpell.SelectedIndex = DropTrainSpell._WantedIndex;
                    AssistSettings.AutoTrainSpell = DropTrainSpell.Items[DropTrainSpell._WantedIndex];
                    SaveNow();
                }
            };
            PageControls[PAGE_CLASS].Add(DropTrainSpell);

            TextTrainInterval = new MirTextBox { Parent = this, Location = new Point(248, 194), Size = new Size(44, 16), MaxLength = 6, CanLoseFocus = true, Font = new Font(Settings.FontName, 8F) };
            TextTrainInterval.TextBox.TextChanged += (o, e) =>
            {
                if (Updating) return;
                int temp;
                if (int.TryParse(TextTrainInterval.Text, out temp))
                    AssistSettings.AutoTrainInterval = Math.Max(200, temp);
                SaveNow();
            };
            PageControls[PAGE_CLASS].Add(TextTrainInterval);
            LabelTrainMs = new MirLabel { AutoSize = true, Parent = this, Location = new Point(298, 196), Text = L("毫秒", "ms") };
            PageControls[PAGE_CLASS].Add(LabelTrainMs);
        }

        private void CreateSkillPage()
        {
            if (PageCreated[PAGE_SKILL]) return;
            PageCreated[PAGE_SKILL] = true;

            //列1 x=14
            CheckBoxSmartFire = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 54), L("自动烈火剑法", "Auto Flaming"),
                L("烈火CD好且状态消失时自动施放", "Cast when ready"));
            CheckBoxSmartFire.Click += (o, e) => { AssistSettings.SmartFireHit = CheckBoxSmartFire.Checked; SaveNow(); };

            CheckBoxTwinDrake = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 76), L("自动双龙斩", "Auto TwinDragon"),
                L("双龙斩状态消失时自动施放", "Keep TwinDrakeBlade up"));
            CheckBoxTwinDrake.Click += (o, e) => { AssistSettings.SmartTwinDrake = CheckBoxTwinDrake.Checked; SaveNow(); };

            CheckBoxBloodDragon = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 98), L("自动血龙剑法", "Auto BloodDragon"),
                L("血龙震状态消失时自动施放(需戴血龙印)", "Keep BloodDragon up (needs seal)"));
            CheckBoxBloodDragon.Click += (o, e) => { AssistSettings.SmartBloodDragon = CheckBoxBloodDragon.Checked; SaveNow(); };

            CheckBoxSmartSheild = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 120), L("自动魔法盾", "Auto Shield"),
                L("魔法盾消失时自动补盾", "Recast MagicShield when it drops"));
            CheckBoxSmartSheild.Click += (o, e) => { AssistSettings.SmartSheild = CheckBoxSmartSheild.Checked; SaveNow(); };

            CheckBoxHiding = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 142), L("自动隐身术", "Auto Hiding"),
                L("隐身消失时自动施放(需护身符, 移动破隐慎开)", "Keep Hiding up (needs amulet)"));
            CheckBoxHiding.Click += (o, e) => { AssistSettings.SmartHiding = CheckBoxHiding.Checked; SaveNow(); };

            CheckBoxUltimate = CreateOptionCheckBox(PAGE_SKILL, new Point(14, 164), L("自动无极真气", "Auto Ultimate"),
                L("无极真气消失时自动施放(需护身符)", "Keep UltimateEnhancer up (needs amulet)"));
            CheckBoxUltimate.Click += (o, e) => { AssistSettings.SmartUltimate = CheckBoxUltimate.Checked; SaveNow(); };

            //列2 x=120
            CheckBoxSmartHaste = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 54), L("自动体迅风", "Auto Haste"),
                L("体迅风(攻速)消失时自动施放", "Keep Haste up"));
            CheckBoxSmartHaste.Click += (o, e) => { AssistSettings.SmartHaste = CheckBoxSmartHaste.Checked; SaveNow(); };

            CheckBoxSmartLightBody = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 76), L("自动风身术", "Auto LightBody"),
                L("风身术(敏捷)消失时自动施放", "Keep LightBody up"));
            CheckBoxSmartLightBody.Click += (o, e) => { AssistSettings.SmartLightBody = CheckBoxSmartLightBody.Checked; SaveNow(); };

            CheckBoxSmartSwiftFeet = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 98), L("自动轻身步", "Auto SwiftFeet"),
                L("轻身步(移速)消失时自动施放", "Keep SwiftFeet up"));
            CheckBoxSmartSwiftFeet.Click += (o, e) => { AssistSettings.SmartSwiftFeet = CheckBoxSmartSwiftFeet.Checked; SaveNow(); };

            CheckBoxSmartMoonLight = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 120), L("自动月影术", "Auto MoonLight"),
                L("月影术(隐身)消失时自动施放; 攻击破隐(慎开)", "Keep MoonLight up"));
            CheckBoxSmartMoonLight.Click += (o, e) => { AssistSettings.SmartMoonLight = CheckBoxSmartMoonLight.Checked; SaveNow(); };

            CheckBoxProtectionField = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 142), L("自动护身气幕", "Auto ProtField"),
                L("护身气幕(防御)消失时自动施放", "Keep ProtectionField up"));
            CheckBoxProtectionField.Click += (o, e) => { AssistSettings.SmartProtectionField = CheckBoxProtectionField.Checked; SaveNow(); };

            CheckBoxImmortalSkin = CreateOptionCheckBox(PAGE_SKILL, new Point(120, 164), L("自动金刚不坏", "Auto ImmortalSkin"),
                L("金刚不坏(减伤)消失时自动施放(10分钟CD)", "Keep ImmortalSkin up"));
            CheckBoxImmortalSkin.Click += (o, e) => { AssistSettings.SmartImmortalSkin = CheckBoxImmortalSkin.Checked; SaveNow(); };

            //列3 x=226
            CheckBoxHeavenlySecrets = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 54), L("自动天上秘术", "Auto Heavenly"),
                L("天上秘术(魔攻)消失时自动施放(10分钟CD)", "Keep HeavenlySecrets up"));
            CheckBoxHeavenlySecrets.Click += (o, e) => { AssistSettings.SmartHeavenlySecrets = CheckBoxHeavenlySecrets.Checked; SaveNow(); };

            CheckBoxEnergyShield = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 76), L("自动先天气功", "Auto EnergyShield"),
                L("先天气功(阴阳盾)消失时自动施放", "Keep EnergyShield up"));
            CheckBoxEnergyShield.Click += (o, e) => { AssistSettings.SmartEnergyShield = CheckBoxEnergyShield.Checked; SaveNow(); };

            CheckBoxCounterAttack = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 98), L("自动天务", "Auto CounterAttack"),
                L("天务buff消失时自动施放(7秒buff/24秒CD)", "Keep CounterAttack up"));
            CheckBoxCounterAttack.Click += (o, e) => { AssistSettings.SmartCounterAttack = CheckBoxCounterAttack.Checked; SaveNow(); };

            CheckBoxHealing = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 120), L("自动治愈术", "Auto Healing"),
                L("HP低于50%时自动对自己施放治愈术", "Self-cast Healing when HP below 50%"));
            CheckBoxHealing.Click += (o, e) => { AssistSettings.SmartHealing = CheckBoxHealing.Checked; SaveNow(); };

            CheckBoxSmartDaMo = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 142), L("自动达摩棍法", "Auto DaMo"),
                L("达摩棍法CD好且状态消失时自动施放", "Cast DaMoGunFa when ready"));
            CheckBoxSmartDaMo.Click += (o, e) => { AssistSettings.SmartDaMo = CheckBoxSmartDaMo.Checked; SaveNow(); };

            CheckBoxChangePoison = CreateOptionCheckBox(PAGE_SKILL, new Point(226, 164), L("自动毒符", "Auto Amulet"),
                L("施放毒/召唤类技能前自动更换对应护身符", "Swap amulets before poison/summon spells"));
            CheckBoxChangePoison.Click += (o, e) => { AssistSettings.SmartChangePoison = CheckBoxChangePoison.Checked; SaveNow(); };

            //列4 x=332
            CheckBoxSmartYiJinJin = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 54), L("自动金刚术", "Auto Barrier"),
                L("金刚术(元素盾)消失时自动施放, 需已蓄满元素球(弓手)", "Recast ElementalBarrier when it drops"));
            CheckBoxSmartYiJinJin.Click += (o, e) => { AssistSettings.SmartElementalBarrier = CheckBoxSmartYiJinJin.Checked; SaveNow(); };

            CheckBoxSmartConcentration = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 76), L("自动气流术", "Auto Concentration"),
                L("气流术(元素蓄力)消失或被打断时自动施放(弓手)", "Recast Concentration when it drops"));
            CheckBoxSmartConcentration.Click += (o, e) => { AssistSettings.SmartConcentration = CheckBoxSmartConcentration.Checked; SaveNow(); };

            CheckBoxSlashingBurst = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 98), L("自动逐日剑法", "Auto SlashBurst"),
                L("锁定目标且贴近时自动施放日闪", "Cast SlashingBurst when target locked"));
            CheckBoxSlashingBurst.Click += (o, e) => { AssistSettings.SmartSlashingBurst = CheckBoxSlashingBurst.Checked; SaveNow(); };

            CheckBoxFlashDash = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 120), L("自动拔刀术", "Auto FlashDash"),
                L("锁定目标且贴近时自动施放拔刀术", "Cast FlashDash when target locked"));
            CheckBoxFlashDash.Click += (o, e) => { AssistSettings.SmartFlashDash = CheckBoxFlashDash.Checked; SaveNow(); };

            CheckBoxXiangLongGunFa = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 142), L("自动降魔棍法", "Auto XiangLong"),
                L("锁定目标且贴近时自动施放降龙棍法", "Cast XiangLongGunFa when target locked"));
            CheckBoxXiangLongGunFa.Click += (o, e) => { AssistSettings.SmartXiangLongGunFa = CheckBoxXiangLongGunFa.Checked; SaveNow(); };

            CheckBoxSpaceThrusting = CreateOptionCheckBox(PAGE_SKILL, new Point(332, 164), L("隔位刺杀", "Space Thrust"),
                L("目标隔2格时自动出刺杀剑气(需已学刺杀剑法)", "Auto thrust when target is 2 cells away"));
            CheckBoxSpaceThrusting.Click += (o, e) => { AssistSettings.SpaceThrusting = CheckBoxSpaceThrusting.Checked; SaveNow(); };
        }

        private void CreateProtectPage()
        {
            if (PageCreated[PAGE_PROTECT]) return;
            PageCreated[PAGE_PROTECT] = true;

            LabelProtectHead = new MirLabel[4];
            LabelProtectHead[0] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(14, 50), Text = L("启用", "On"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            LabelProtectHead[1] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(44, 50), Text = L("物品类别", "Category"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            LabelProtectHead[2] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(180, 50), Text = L("百分比%", "Percent"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            LabelProtectHead[3] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(234, 50), Text = L("冷却(毫秒)", "Cooldown"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            for (int i = 0; i < 4; i++) PageControls[PAGE_PROTECT].Add(LabelProtectHead[i]);

            CheckBoxProtectRow = new MirCheckBox[6];
            LabelProtectRow = new MirLabel[6];
            TextProtectPercent = new MirTextBox[6];
            TextProtectCooldown = new MirTextBox[6];
            for (int i = 0; i < 6; i++)
            {
                int y = 70 + i * 26;
                int idx = i;

                CheckBoxProtectRow[i] = CreateOptionCheckBox(PAGE_PROTECT, new Point(14, y), "",
                    L(AssistSettings.Protect2Names[i] + " 自动使用开关", "toggle row"));
                CheckBoxProtectRow[i].Click += (o, e) => { AssistSettings.Protect2Enabled[idx] = CheckBoxProtectRow[idx].Checked; SaveNow(); };

                LabelProtectRow[i] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(44, y), Text = L(AssistSettings.Protect2Names[i], "row") };
                PageControls[PAGE_PROTECT].Add(LabelProtectRow[i]);

                TextProtectPercent[i] = new MirTextBox { Parent = this, Location = new Point(180, y - 2), Size = new Size(34, 16), MaxLength = 3, CanLoseFocus = true, Font = new Font(Settings.FontName, 8F) };
                TextProtectPercent[i].TextBox.TextChanged += (o, e) =>
                {
                    if (Updating) return;
                    int temp;
                    if (int.TryParse(TextProtectPercent[idx].Text, out temp))
                        AssistSettings.Protect2Percent[idx] = Math.Max(1, Math.Min(100, temp));
                    SaveNow();
                };
                PageControls[PAGE_PROTECT].Add(TextProtectPercent[i]);

                TextProtectCooldown[i] = new MirTextBox { Parent = this, Location = new Point(234, y - 2), Size = new Size(68, 16), MaxLength = 7, CanLoseFocus = true, Font = new Font(Settings.FontName, 8F) };
                TextProtectCooldown[i].TextBox.TextChanged += (o, e) =>
                {
                    if (Updating) return;
                    int temp;
                    if (int.TryParse(TextProtectCooldown[idx].Text, out temp))
                        AssistSettings.Protect2Cooldown[idx] = Math.Max(100, temp);
                    SaveNow();
                };
                PageControls[PAGE_PROTECT].Add(TextProtectCooldown[i]);
            }

            //底部占位(挂机)
            TextHuntDelay_PH = new MirTextBox { Parent = this, Location = new Point(14, 234), Size = new Size(40, 16), MaxLength = 6, CanLoseFocus = true, Font = new Font(Settings.FontName, 8F), Text = "200", Enabled = false };
            PageControls[PAGE_PROTECT].Add(TextHuntDelay_PH);
            CheckBoxAutoHunt_PH = CreateOptionCheckBox(PAGE_PROTECT, new Point(64, 234), L("自动挂机", "Auto Hunt"),
                L("挂机功能未开放(占位)", "Placeholder"));
            CheckBoxAutoHunt_PH.Enabled = false;
        }

        private void CreateItemPage()
        {
            if (PageCreated[PAGE_ITEM]) return;
            PageCreated[PAGE_ITEM] = true;

            CheckBoxAutoPick = CreateOptionCheckBox(PAGE_ITEM, new Point(14, 50), L("自动拾取", "Auto Pickup"),
                L("地面新物品自动列入下表, 拾取勾选=捡", "New drops are listed below"));
            CheckBoxAutoPick.Click += (o, e) => { AssistSettings.AutoPick = CheckBoxAutoPick.Checked; SaveNow(); };

            //表头
            LabelHeadName = new MirLabel { AutoSize = true, Parent = this, Location = new Point(26, 74), Text = L("名称", "Name"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            LabelHeadShow = new MirLabel { AutoSize = true, Parent = this, Location = new Point(224, 74), Text = L("显名", "Show"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            LabelHeadPick = new MirLabel { AutoSize = true, Parent = this, Location = new Point(286, 74), Text = L("拾取", "Pick"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            PageControls[PAGE_ITEM].Add(LabelHeadName);
            PageControls[PAGE_ITEM].Add(LabelHeadShow);
            PageControls[PAGE_ITEM].Add(LabelHeadPick);

            FilterNameLabel = new MirLabel[FilterRows];
            FilterShowCheck = new MirCheckBox[FilterRows];
            FilterPickCheck = new MirCheckBox[FilterRows];
            for (int i = 0; i < FilterRows; i++)
            {
                int y = 92 + i * 18;
                int j = i;
                FilterNameLabel[i] = new MirLabel { AutoSize = true, Parent = this, Location = new Point(26, y), Text = "", ForeColour = Color.FromArgb(255, 225, 225, 225) };
                PageControls[PAGE_ITEM].Add(FilterNameLabel[i]);

                FilterShowCheck[i] = new MirCheckBox { Index = 2086, UnTickedIndex = 2086, TickedIndex = 2087, Parent = this, Location = new Point(228, y - 2), Library = Libraries.Prguse, Visible = false };
                FilterShowCheck[i].Click += (o, e) => FilterRowClick(j, true);
                PageControls[PAGE_ITEM].Add(FilterShowCheck[i]);

                FilterPickCheck[i] = new MirCheckBox { Index = 2086, UnTickedIndex = 2086, TickedIndex = 2087, Parent = this, Location = new Point(288, y - 2), Library = Libraries.Prguse, Visible = false };
                FilterPickCheck[i].Click += (o, e) => FilterRowClick(j, false);
                PageControls[PAGE_ITEM].Add(FilterPickCheck[i]);
            }

            //右侧竖滚动条(与下拉框同款素材): 上箭头2021 / 下箭头2024 / 可拖滑块2015
            FilterUpButton = new MirButton
            {
                Index = 2021, HoverIndex = 2022, PressedIndex = 2023,
                Library = Libraries.Prguse, Parent = this,
                Location = new Point(ScrollX - 2, 92), Sound = SoundList.ButtonA,
            };
            PageControls[PAGE_ITEM].Add(FilterUpButton);
            FilterUpButton.Click += (o, e) => { if (FilterScroll > 0) { FilterScroll--; UpdateFilterRows(); } };

            FilterDownButton = new MirButton
            {
                Index = 2024, HoverIndex = 2025, PressedIndex = 2026,
                Library = Libraries.Prguse, Parent = this,
                Location = new Point(ScrollX - 2, 240), Sound = SoundList.ButtonA,
            };
            PageControls[PAGE_ITEM].Add(FilterDownButton);
            FilterDownButton.Click += (o, e) =>
            {
                int count = GameScene.Scene != null && GameScene.Scene.AssistHelper != null ? GameScene.Scene.AssistHelper.ItemFilterList.Count : 0;
                if (FilterScroll + FilterRows < count) { FilterScroll++; UpdateFilterRows(); }
            };

            FilterScrollBar = new MirButton
            {
                Index = 2015, HoverIndex = 2016, PressedIndex = 2017,
                Library = Libraries.Prguse, Parent = this,
                Location = new Point(ScrollX, ScrollTopY),
                Movable = true,
                Sound = SoundList.ButtonA,
            };
            PageControls[PAGE_ITEM].Add(FilterScrollBar);
            FilterScrollBar.OnMoving += FilterScrollBarMoving;

            FilterPosLabel = new MirLabel { AutoSize = true, Parent = this, Location = new Point(292, 268), Text = "0 / 0", Font = new Font(Settings.FontName, 7F) };
            PageControls[PAGE_ITEM].Add(FilterPosLabel);

            //搜索区(右侧)
            LabelSearch = new MirLabel { AutoSize = true, Parent = this, Location = new Point(330, 74), Text = L("查找物品", "Find Item"), ForeColour = Color.FromArgb(255, 255, 225, 130) };
            PageControls[PAGE_ITEM].Add(LabelSearch);

            TextSearch = new MirTextBox
            {
                Parent = this,
                Location = new Point(330, 92),
                Size = new Size(112, 16),
                MaxLength = 20,
                CanLoseFocus = true,
                Font = new Font(Settings.FontName, 8F),
                Text = "屠龙",
                BackColour = Color.FromArgb(255, 30, 30, 30), //必须不透明(alpha=255): MirTextBox内嵌WinForms原生控件, 透明色会抛异常导致进游戏崩溃
                Border = true,
                BorderColour = Color.FromArgb(220, 110, 110, 110),
            };
            PageControls[PAGE_ITEM].Add(TextSearch);

            ButtonSearch = new MirButton
            {
                Index = 242,
                HoverIndex = 242,
                PressedIndex = 243,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(348, 112),
                Size = new Size(64, 25),
                Sound = SoundList.ButtonA,
            };
            ButtonSearch.Click += (o, e) => SearchItems();
            PageControls[PAGE_ITEM].Add(ButtonSearch);

            MirLabel searchBtnLabel = new MirLabel
            {
                AutoSize = false,
                NotControl = true,
                Parent = this,
                Location = new Point(348, 112),
                Size = new Size(64, 25),
                Text = L("搜索", "Search"),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(255, 255, 235, 150),
            };
            PageControls[PAGE_ITEM].Add(searchBtnLabel);

            LabelSearchResult = new MirLabel
            {
                AutoSize = false,
                Size = new Size(114, 84),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.Top,
                Parent = this,
                Location = new Point(330, 140),
                Text = "",
                ForeColour = Color.FromArgb(255, 170, 170, 170),
                Font = new Font(Settings.FontName, 7F),
            };
            PageControls[PAGE_ITEM].Add(LabelSearchResult);
        }

        //============ 通用辅助 ============
        private MirCheckBox CreateOptionCheckBox(int page, Point location, string text, string hint)
        {
            MirCheckBox box = new MirCheckBox
            {
                Index = 2086,
                UnTickedIndex = 2086,
                TickedIndex = 2087,
                Parent = this,
                Location = location,
                Library = Libraries.Prguse,
                LabelText = text,
                Hint = hint,
            };
            PageControls[page].Add(box);
            return box;
        }

        private MirDropDownBox CreatePHDropDown(int page, Point location, int width, string defaultText)
        {
            MirDropDownBox box = new MirDropDownBox
            {
                Parent = this,
                Location = location,
                Size = new Size(width, 16),
                Enabled = false,
                Items = new List<string> { string.IsNullOrEmpty(defaultText) ? " " : defaultText },
            };
            box.SelectedIndex = 0;
            PageControls[page].Add(box);
            return box;
        }

        //音量拖条: 与选项窗口(OptionDialog)同款 —— 468按音量百分比部分绘制(自带进度样式) + Prguse 20滑块
        private MirImageControl CreateVolumeBar(Point location, bool isMusic)
        {
            MirImageControl track = new MirImageControl
            {
                Parent = this,
                Location = location,
                Size = new Size(76, 19),
                Index = 468,
                Library = Libraries.Prguse2,
                DrawImage = false,
                Hint = "0%",
            };
            PageControls[PAGE_BASE].Add(track);

            MirImageControl knob = new MirImageControl
            {
                Parent = this,
                NotControl = true,
                Index = 20,
                Library = Libraries.Prguse,
            };
            PageControls[PAGE_BASE].Add(knob);

            if (isMusic) MusicKnob = knob; else SoundKnob = knob;

            track.MouseDown += (o, e) => VolumeDrag(track, isMusic, e);
            track.MouseMove += (o, e) => VolumeDrag(track, isMusic, e);
            track.BeforeDraw += (o, e) =>
            {
                int vol = isMusic ? Settings.MusicVolume : Settings.Volume;
                double percent = Math.Min(1D, vol / 100D);
                int fillW = (int)((track.Size.Width - 2) * percent);
                track.Hint = vol + "%";

                if (track.Library != null && fillW > 0)
                {
                    Rectangle section = new Rectangle { Size = new Size(fillW, track.Size.Height) };
                    track.Library.Draw(track.Index, section, track.DisplayLocation, Color.White, false);
                }

                knob.Location = new Point(track.Location.X + (percent > 0 ? Math.Min(fillW + 1, track.Size.Width - 8) : 0), track.Location.Y - 2);
            };
            return track;
        }

        private int _lastDiagVol = -1;

        private void VolumeDrag(MirImageControl track, bool isMusic, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            try
            {
                Point p = e.Location.Subtract(track.DisplayLocation);
                int vol = p.X * 100 / Math.Max(1, track.Size.Width);
                if (vol < 0) vol = 0;
                if (vol > 100) vol = 100;

                if (isMusic) Settings.MusicVolume = (byte)vol;
                else Settings.Volume = (byte)vol;

                track.Hint = vol + "%";

                //诊断输出(节流: 值变化才提示), 定位"拖动是否生效"后移除
                if (_lastDiagVol != vol)
                {
                    _lastDiagVol = vol;
                    Diag((isMusic ? "音乐" : "声音") + "音量 = " + vol);
                }

                SaveNow();
            }
            catch
            {
                //拖动异常不允许影响游戏
            }
        }

        //诊断: 聊天栏输出(排查用, 稳定后移除)
        private static void Diag(string message)
        {
            try
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat("[辅助] " + message, ChatType.Hint);
            }
            catch { }
        }

        //窗口模式应用(复刻 CMain.ToggleFullScreen 的应用逻辑)
        private static void ApplyWindowMode()
        {
            try
            {
                Program.Form.FormBorderStyle = Settings.FullScreen || Settings.Borderless ? FormBorderStyle.None : FormBorderStyle.FixedDialog;
                Program.Form.TopMost = Settings.FullScreen;
                DXManager.Parameters.Windowed = !Settings.FullScreen;
                Program.Form.ClientSize = new Size(Settings.ScreenWidth, Settings.ScreenHeight);
                DXManager.ResetDevice();

                if (MirScene.ActiveScene == GameScene.Scene && GameScene.Scene != null && GameScene.Scene.MapControl != null)
                    GameScene.Scene.MapControl.FloorValid = false;

                Rectangle screen = Screen.PrimaryScreen.Bounds;
                Program.Form.Location = new Point((screen.Width - Program.Form.ClientSize.Width) / 2, (screen.Height - Program.Form.ClientSize.Height) / 2);
            }
            catch
            {
                //窗口模式切换失败不影响游戏
            }
        }

        //变更即存(角色辅助ini + 过滤表 + 全局ini)
        private void SaveNow()
        {
            AssistSettings.Save();
            if (GameScene.Scene != null && GameScene.Scene.AssistHelper != null)
                GameScene.Scene.AssistHelper.Save();
            Settings.Save();
        }

        //============ 页签切换 ============
        private void TabClick(int i)
        {
            //物品设置标签: 已在物品页(视图B)时再点一次→循环切到保护视图A; 否则→物品页(视图B)
            if (i == PAGE_ITEM)
            {
                SwitchTab(CurrentPage == PAGE_ITEM ? PAGE_PROTECT : PAGE_ITEM);
                return;
            }
            SwitchTab(i);
        }

        private void SwitchTab(int j)
        {
            CurrentPage = j;

            //懒加载: 首次进入该页才创建控件(分摊创建开销, 首次呼出只有基本页)
            switch (j)
            {
                case PAGE_BASE: CreateBasePage(); break;
                case PAGE_CLASS: CreateClassPage(); break;
                case PAGE_PROTECT: CreateProtectPage(); break;
                case PAGE_SKILL: CreateSkillPage(); break;
                case PAGE_ITEM: CreateItemPage(); break;
            }

            for (int i = 0; i < TabPageButton.Length; ++i)
                TabPageButton[i].Index = i == j ? 243 : 242; //选中页换贴图

            for (int p = 0; p < PageControls.Length; p++)
                foreach (MirControl control in PageControls[p])
                    control.Visible = p == j;

            if (j == PAGE_ITEM)
                UpdateFilterRows();

            if (j == PAGE_CLASS)
                RefreshTrainDropdown();
        }

        //============ 自动练功下拉 ============
        private void RefreshTrainDropdown()
        {
            if (!PageCreated[PAGE_CLASS] || DropTrainSpell == null) return;
            if (GameScene.User == null) return;

            Updating = true;

            List<string> names = new List<string> { "(未选择)" };
            foreach (ClientMagic magic in GameScene.User.Magics)
                names.Add(magic.Name);

            DropTrainSpell.Items = names;

            int sel = 0;
            if (!string.IsNullOrEmpty(AssistSettings.AutoTrainSpell))
            {
                for (int i = 0; i < names.Count; i++)
                    if (names[i] == AssistSettings.AutoTrainSpell) { sel = i; break; }
            }
            DropTrainSpell.SelectedIndex = sel;

            Updating = false;
        }

        //============ 物品表格(视图B) ============
        private void UpdateFilterRows()
        {
            if (!PageCreated[PAGE_ITEM] || FilterNameLabel == null) return;
            if (GameScene.Scene == null || GameScene.Scene.AssistHelper == null) return;

            ItemFilter[] items = GameScene.Scene.AssistHelper.ItemFilterList.Values.ToArray();
            if (FilterScroll > 0 && FilterScroll + FilterRows > items.Length)
                FilterScroll = Math.Max(0, items.Length - FilterRows);

            for (int i = 0; i < FilterRows; i++)
            {
                int idx = FilterScroll + i;
                if (idx < items.Length)
                {
                    FilterRowNames[i] = items[idx].Name;
                    FilterNameLabel[i].Text = items[idx].Name;
                    FilterNameLabel[i].Visible = true;
                    FilterShowCheck[i].Visible = true;
                    FilterShowCheck[i].Checked = items[idx].ShowName;
                    FilterPickCheck[i].Visible = true;
                    FilterPickCheck[i].Checked = items[idx].Pick;
                }
                else
                {
                    FilterRowNames[i] = null;
                    FilterNameLabel[i].Visible = false;
                    FilterShowCheck[i].Visible = false;
                    FilterPickCheck[i].Visible = false;
                }
            }

            FilterPosLabel.Text = (items.Length > 0 ? FilterScroll + 1 : 0) + " / " + items.Length;

            //滚动条状态同步: 滑块按比例定位, 不足一页时隐藏滑块, 到顶/到底箭头置灰
            int maxScroll = Math.Max(0, items.Length - FilterRows);
            FilterScrollBar.Visible = maxScroll > 0;
            FilterScrollBar.Location = new Point(ScrollX, maxScroll > 0 ? ScrollTopY + (ScrollBottomY - ScrollTopY) * FilterScroll / maxScroll : ScrollTopY);
            FilterUpButton.Enabled = FilterScroll > 0;
            FilterDownButton.Enabled = FilterScroll + FilterRows < items.Length;
        }

        //滑块拖动: y位置换算成列表滚动位置(仿 MirDropDownBox 滚动条)
        private void FilterScrollBarMoving(object sender, MouseEventArgs e)
        {
            int y = FilterScrollBar.Location.Y;
            if (y > ScrollBottomY) y = ScrollBottomY;
            if (y < ScrollTopY) y = ScrollTopY;
            FilterScrollBar.Location = new Point(ScrollX, y);

            int count = GameScene.Scene != null && GameScene.Scene.AssistHelper != null ? GameScene.Scene.AssistHelper.ItemFilterList.Count : 0;
            int maxScroll = Math.Max(0, count - FilterRows);
            if (maxScroll > 0)
                FilterScroll = (y - ScrollTopY) * maxScroll / (ScrollBottomY - ScrollTopY);

            UpdateFilterRows();
        }

        private void FilterRowClick(int row, bool isShow)
        {
            string name = FilterRowNames[row];
            if (name == null) return;
            if (GameScene.Scene == null || GameScene.Scene.AssistHelper == null) return;
            if (!GameScene.Scene.AssistHelper.ItemFilterList.ContainsKey(name)) return;

            if (isShow)
                GameScene.Scene.AssistHelper.ItemFilterList[name].ShowName = FilterShowCheck[row].Checked;
            else
                GameScene.Scene.AssistHelper.ItemFilterList[name].Pick = FilterPickCheck[row].Checked;

            SaveNow();
        }

        private void SearchItems()
        {
            if (GameScene.Scene == null || GameScene.Scene.AssistHelper == null) return;

            string key = TextSearch.Text == null ? "" : TextSearch.Text.Trim();
            if (string.IsNullOrEmpty(key)) return;

            List<string> hits = GameScene.ItemInfoList
                .Where(info => info != null && info.Name != null && info.Name.Contains(key))
                .Select(info => info.Name)
                .Distinct()
                .ToList();

            int added = 0;
            string firstName = null;
            foreach (string name in hits)
            {
                if (firstName == null) firstName = name;
                if (!GameScene.Scene.AssistHelper.ItemFilterList.ContainsKey(name))
                {
                    GameScene.Scene.AssistHelper.ItemFilterList[name] = new ItemFilter { Name = name, Pick = true, ShowName = true };
                    added++;
                }
            }

            //滚动定位到第一个匹配
            if (firstName != null)
            {
                ItemFilter[] items = GameScene.Scene.AssistHelper.ItemFilterList.Values.ToArray();
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i].Name == firstName)
                    {
                        FilterScroll = Math.Max(0, Math.Min(i, Math.Max(0, items.Length - FilterRows)));
                        break;
                    }
                }
            }

            LabelSearchResult.Text = L("找到 " + hits.Count + " 项" + (added > 0 ? ", 新增 " + added + " 项" : ""), hits.Count + " found");
            UpdateFilterRows();
            SaveNow();
        }

        //============ 回填 ============
        public void RefreshValues()
        {
            if (GameScene.Scene == null || GameScene.Scene.AssistHelper == null) return;

            Updating = true;

            //基本页(已创建才回填)
            if (PageCreated[PAGE_BASE])
            {
                CheckBoxSkillMode.Checked = Settings.SkillMode;
                CheckBoxSkillBar.Checked = Settings.SkillBar;
                CheckBoxEffect.Checked = Settings.Effect;
                CheckBoxDropView.Checked = Settings.DropView;
                CheckBoxNameView.Checked = Settings.NameView;
                CheckBoxMonsterName.Checked = AssistSettings.ShowMonsterName;
                CheckBoxHPView.Checked = Settings.HPView;
                CheckBoxHideDead.Checked = AssistSettings.HideDead;
                CheckBoxShowDamage.Checked = AssistSettings.ShowDamage;

                CheckBoxNewMove.Checked = Settings.NewMove;
                CheckBoxFreeShift.Checked = AssistSettings.FreeShift;
                CheckBoxShowLevel.Checked = AssistSettings.ShowLevel;
                CheckBoxShowTransform.Checked = AssistSettings.ShowTransform;
                CheckBoxShowGuildName.Checked = AssistSettings.ShowGuildName;
                CheckBoxShowHeal.Checked = AssistSettings.ShowHeal;
                CheckBoxDropNotice.Checked = !AssistSettings.HideSystem2;
                CheckBoxShowPing.Checked = AssistSettings.ShowPing;
                CheckBoxShowHealth.Checked = AssistSettings.ShowHealth;

                CheckBoxTargetDead.Checked = Settings.TargetDead;
                CheckBoxExpGain.Checked = AssistSettings.ShowExpGain;
                CheckBoxWeather.Checked = AssistSettings.EnableWeather;
                CheckBoxElements.Checked = AssistSettings.ShowElements;
                CheckBoxShowGroupInfo.Checked = AssistSettings.ShowGroupInfo;
                CheckBoxAllowObserve.Checked = GameScene.AllowObserve;
                CheckBoxWindowed.Checked = !Settings.FullScreen;
                CheckBoxBorderless.Checked = Settings.Borderless;
                CheckBoxAutoLogin.Checked = Settings.AutoLogin;
            }

            //职业页
            if (PageCreated[PAGE_CLASS])
            {
                CheckBoxAutoTrain.Checked = AssistSettings.AutoTrain;
                TextTrainInterval.Text = AssistSettings.AutoTrainInterval.ToString();
                RefreshTrainDropdown();
            }

            //技能页
            if (PageCreated[PAGE_SKILL])
            {
                CheckBoxSmartFire.Checked = AssistSettings.SmartFireHit;
                CheckBoxTwinDrake.Checked = AssistSettings.SmartTwinDrake;
                CheckBoxBloodDragon.Checked = AssistSettings.SmartBloodDragon;
                CheckBoxSmartSheild.Checked = AssistSettings.SmartSheild;
                CheckBoxHiding.Checked = AssistSettings.SmartHiding;
                CheckBoxUltimate.Checked = AssistSettings.SmartUltimate;
                CheckBoxSmartHaste.Checked = AssistSettings.SmartHaste;
                CheckBoxSmartLightBody.Checked = AssistSettings.SmartLightBody;
                CheckBoxSmartSwiftFeet.Checked = AssistSettings.SmartSwiftFeet;
                CheckBoxSmartMoonLight.Checked = AssistSettings.SmartMoonLight;
                CheckBoxProtectionField.Checked = AssistSettings.SmartProtectionField;
                CheckBoxImmortalSkin.Checked = AssistSettings.SmartImmortalSkin;
                CheckBoxHeavenlySecrets.Checked = AssistSettings.SmartHeavenlySecrets;
                CheckBoxEnergyShield.Checked = AssistSettings.SmartEnergyShield;
                CheckBoxCounterAttack.Checked = AssistSettings.SmartCounterAttack;
                CheckBoxHealing.Checked = AssistSettings.SmartHealing;
                CheckBoxSmartDaMo.Checked = AssistSettings.SmartDaMo;
                CheckBoxChangePoison.Checked = AssistSettings.SmartChangePoison;
                CheckBoxSmartYiJinJin.Checked = AssistSettings.SmartElementalBarrier;
                CheckBoxSmartConcentration.Checked = AssistSettings.SmartConcentration;
                CheckBoxSlashingBurst.Checked = AssistSettings.SmartSlashingBurst;
                CheckBoxFlashDash.Checked = AssistSettings.SmartFlashDash;
                CheckBoxXiangLongGunFa.Checked = AssistSettings.SmartXiangLongGunFa;
                CheckBoxSpaceThrusting.Checked = AssistSettings.SpaceThrusting;
            }

            //物品A页(保护)
            if (PageCreated[PAGE_PROTECT])
            {
                for (int i = 0; i < 6; i++)
                {
                    CheckBoxProtectRow[i].Checked = AssistSettings.Protect2Enabled[i];
                    TextProtectPercent[i].Text = AssistSettings.Protect2Percent[i].ToString();
                    TextProtectCooldown[i].Text = AssistSettings.Protect2Cooldown[i].ToString();
                }
            }

            //物品B页
            if (PageCreated[PAGE_ITEM])
            {
                CheckBoxAutoPick.Checked = AssistSettings.AutoPick;
                UpdateFilterRows();
            }

            Updating = false;
        }

        public void Hide()
        {
            if (!Visible) return;
            Visible = false;
        }

        public void Show()
        {
            if (Visible) return;
            RefreshValues();
            SwitchTab(CurrentPage);
            Visible = true;
        }
    }
}
