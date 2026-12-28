using Server.MirScripting;
using System.Diagnostics;

namespace Server
{
    /// <summary>
    /// 脚本模块中心(JsScripting 总控面板).
    /// Tab1 模块管理:
    ///   - 模块列表: 启用状态/NPC与物品与任务挂牌数/最后加载时间/加载错误
    ///   - 一键 启用/停用(写回manifest.json并热生效, 停用即回退经典@@脚本)
    ///   - 热重载全部模块(与游戏内GM命令 @ReloadJS 同源)
    ///   - 绑定明细: 选中模块接管了哪些NPC/物品/任务挂牌
    ///   - 错误日志: 脚本编译/执行异常实时滚动(数据来自 JsScriptHost 环形缓冲)
    /// Tab2 自定义任务:
    ///   - 新建任务: 写任务数据库(EditEnvir) + 生成 Envir\Quests txt模板(UTF-8)
    ///   - 任务挂牌: 把 任务编号(正=接取/负=交付) 写入模块 manifest 的 quests 段,
    ///     复刻原版Lua脚本末尾 QUESTS = {366,-366,...} 机制(改txt [Quests]段之外的另一条路)
    ///   - 任务总表: 浏览当前运行库全部任务
    /// </summary>
    public class JsModuleCenterForm : Form
    {
        // ---- 控件: Tab1 模块管理 ----
        private readonly ListView _modulesLv;      // 模块列表
        private readonly ListView _bindLv;         // 选中模块的绑定明细
        private readonly ListBox _errList;         // 错误日志
        private readonly Button _btnToggle;        // 启用/停用
        private readonly Button _btnReload;        // 全部重载
        private readonly Button _btnOpenDir;       // 打开模块目录
        private readonly Button _btnClearErr;      // 清空日志
        private readonly Label _bindLabel;         // "绑定明细"标题(随选中模块变化)
        private readonly System.Windows.Forms.Timer _timer;   // 定时刷新(状态+日志)

        // ---- 控件: Tab2 自定义任务 ----
        private readonly TextBox _tbQIndex, _tbQName, _tbQGroup, _tbQFile, _tbQMin, _tbQMax, _tbQReq;
        private readonly ComboBox _cmbQType, _cmbQClass;
        private readonly Button _btnQCreate;
        private readonly ComboBox _cmbBModule;
        private readonly TextBox _tbBNpc, _tbBIds;
        private readonly Button _btnBWrite, _btnBRead;
        private readonly ListView _questLv;        // 任务总表
        private readonly Button _btnQRefresh;

        public JsModuleCenterForm()
        {
            Text = "脚本模块中心 (Envir\\JsScripts · 热重载 · 与 @ReloadJS 同源)";
            Size = new Size(980, 720);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;

            var tabs = new TabControl { Dock = DockStyle.Fill };

            // ============================================================ Tab1 模块管理
            var tab1 = new TabPage("模块管理");

            _modulesLv = new ListView
            {
                Dock = DockStyle.Top,
                Height = 190,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = true,
            };
            _modulesLv.Columns.Add("模块目录", 110);
            _modulesLv.Columns.Add("显示名", 120);
            _modulesLv.Columns.Add("状态", 56);
            _modulesLv.Columns.Add("NPC绑定", 64);
            _modulesLv.Columns.Add("物品绑定", 66);
            _modulesLv.Columns.Add("任务挂牌", 66);
            _modulesLv.Columns.Add("最后加载", 120);
            _modulesLv.Columns.Add("加载错误", 240);
            _modulesLv.SelectedIndexChanged += (s, e) => RefreshBindings();

            var btnPanel = new Panel { Dock = DockStyle.Top, Height = 44 };
            _btnToggle = MkBtn("启用/停用(选中)", 10, 8, 140, ToggleSelected);
            _btnReload = MkBtn("全部重载(热)", 158, 8, 120, (s, e) => { JsScriptHost.ReloadAllModules(); RefreshModules(); });
            _btnOpenDir = MkBtn("打开模块目录", 286, 8, 120, (s, e) => OpenModuleDir());
            _btnClearErr = MkBtn("清空日志", 414, 8, 90, (s, e) => { JsScriptHost.ClearErrors(); RefreshErrors(); });
            btnPanel.Controls.Add(_btnToggle);
            btnPanel.Controls.Add(_btnReload);
            btnPanel.Controls.Add(_btnOpenDir);
            btnPanel.Controls.Add(_btnClearErr);

            _bindLabel = new Label { Dock = DockStyle.Top, Height = 24, Text = "绑定明细(点击上方模块查看)", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
            _bindLv = new ListView
            {
                Dock = DockStyle.Top,
                Height = 170,
                View = View.Details,
                FullRowSelect = true,
            };
            _bindLv.Columns.Add("类型", 70);
            _bindLv.Columns.Add("NPC脚本路径 / 物品名", 300);
            _bindLv.Columns.Add("JS文件 / 任务编号", 280);
            _bindLv.Columns.Add("状态", 70);

            var errLabel = new Label { Dock = DockStyle.Top, Height = 24, Text = "错误日志(实时 · 上限300条 · 脚本异常不会崩服)", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
            _errList = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9F), IntegralHeight = false };

            // Dock布局: 填充控件必须最先加入, 其余按"视觉自下而上"顺序添加
            tab1.Controls.Add(_errList);
            tab1.Controls.Add(errLabel);
            tab1.Controls.Add(_bindLv);
            tab1.Controls.Add(_bindLabel);
            tab1.Controls.Add(btnPanel);
            tab1.Controls.Add(_modulesLv);

            // ============================================================ Tab2 自定义任务
            var tab2 = new TabPage("自定义任务");

            // --- 新建任务 ---
            var gCreate = new GroupBox { Dock = DockStyle.Top, Height = 132, Text = " 新建任务(写入任务数据库 + 生成 Envir\\Quests 模板, 保存数据库并重启后生效) " };
            int y1 = 26;
            MkLbl(gCreate, "编号:", 14, y1); _tbQIndex = MkTb(gCreate, 56, y1 - 3, 56);
            MkLbl(gCreate, "名称:", 126, y1); _tbQName = MkTb(gCreate, 162, y1 - 3, 130);
            MkLbl(gCreate, "分组:", 306, y1); _tbQGroup = MkTb(gCreate, 342, y1 - 3, 110);
            MkLbl(gCreate, "类型:", 466, y1); _cmbQType = new ComboBox { Parent = gCreate, Location = new Point(502, y1 - 3), Width = 92, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string t in new[] { "0 普通", "1 每日", "2 可重复", "3 剧情" }) _cmbQType.Items.Add(t);
            _cmbQType.SelectedIndex = 0;
            MkLbl(gCreate, "职业:", 606, y1); _cmbQClass = new ComboBox { Parent = gCreate, Location = new Point(642, y1 - 3), Width = 96, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string t in new[] { "63 全职业", "1 战士", "2 法师", "4 道士", "8 刺客", "16 弓手", "32 武僧" }) _cmbQClass.Items.Add(t);
            _cmbQClass.SelectedIndex = 0;
            int y2 = 58;
            MkLbl(gCreate, "最低等级:", 14, y2); _tbQMin = MkTb(gCreate, 76, y2 - 3, 46); _tbQMin.Text = "1";
            MkLbl(gCreate, "最高等级:", 136, y2); _tbQMax = MkTb(gCreate, 198, y2 - 3, 52); _tbQMax.Text = "65535";
            MkLbl(gCreate, "前置任务:", 264, y2); _tbQReq = MkTb(gCreate, 326, y2 - 3, 52); _tbQReq.Text = "0";
            MkLbl(gCreate, "txt文件(相对路径):", 392, y2); _tbQFile = MkTb(gCreate, 512, y2 - 3, 190);
            _btnQCreate = MkBtn("创建任务", 716, y2 - 6, 96, CreateQuest);
            var hint1 = MkLbl(gCreate, "txt文件示例: 自定义\\我的任务1  →  Envir\\Quests\\自定义\\我的任务1.txt (编号留空=自动分配)", 14, 92);
            hint1.ForeColor = Color.Gray;

            // --- 任务挂牌(manifest quests) ---
            var gBind = new GroupBox { Dock = DockStyle.Top, Height = 108, Text = " 任务挂牌(写入模块manifest的quests段 · 复刻原版Lua QUESTS机制 · 热生效) " };
            int y3 = 28;
            MkLbl(gBind, "模块:", 14, y3); _cmbBModule = new ComboBox { Parent = gBind, Location = new Point(56, y3 - 3), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            MkLbl(gBind, "NPC脚本路径:", 218, y3); _tbBNpc = MkTb(gBind, 300, y3 - 3, 270);
            MkLbl(gBind, "任务编号:", 582, y3); _tbBIds = MkTb(gBind, 640, y3 - 3, 172);
            int y4 = 62;
            _btnBWrite = MkBtn("写入挂牌", 56, y4, 96, WriteQuestBinding);
            _btnBRead = MkBtn("读取该NPC现挂牌", 166, y4, 130, ReadQuestBinding);
            var hint2 = MkLbl(gBind, "编号: 正数=接取 负数=交付, 空格/逗号分隔, 例: 366 -366 367 · NPC路径与Envir\\NPCs目录一致, 例: 昆仑\\黑暗三清\\加文 · 写入后游戏内GM执行 @ReloadJS 即时生效", 310, y4 + 4);
            hint2.ForeColor = Color.Gray;

            // --- 任务总表 ---
            var questLabel = new Label { Dock = DockStyle.Top, Height = 24, Text = "任务总表(运行库只读 · 点刷新加载)", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
            var questBtnPanel = new Panel { Dock = DockStyle.Top, Height = 34 };
            _btnQRefresh = MkBtn("刷新列表", 10, 4, 96, (s, e) => LoadQuestList());
            questBtnPanel.Controls.Add(_btnQRefresh);
            _questLv = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = true,
            };
            _questLv.Columns.Add("编号", 54);
            _questLv.Columns.Add("名称", 200);
            _questLv.Columns.Add("分组", 150);
            _questLv.Columns.Add("类型", 60);
            _questLv.Columns.Add("前置", 50);
            _questLv.Columns.Add("txt文件", 330);

            tab2.Controls.Add(_questLv);
            tab2.Controls.Add(questBtnPanel);
            tab2.Controls.Add(questLabel);
            tab2.Controls.Add(gBind);
            tab2.Controls.Add(gCreate);

            tabs.TabPages.Add(tab1);
            tabs.TabPages.Add(tab2);
            Controls.Add(tabs);

            // 定时器: 1.5秒刷新模块状态与错误日志(快照读取, 线程安全)
            _timer = new System.Windows.Forms.Timer { Interval = 1500 };
            _timer.Tick += (s, e) => { RefreshModules(); RefreshErrors(); RefreshModuleCombo(); };
            _timer.Start();

            Load += (s, e) =>
            {
                RefreshModules();
                RefreshErrors();
                RefreshModuleCombo();
                SuggestQuestIndex();
                LoadQuestList();
            };
        }

        // ==================================================================================
        // Tab1 数据刷新
        // ==================================================================================

        /// <summary>刷新模块列表(保留当前选中, 便于观察状态变化)</summary>
        private void RefreshModules()
        {
            string selected = _modulesLv.SelectedItems.Count > 0 ? _modulesLv.SelectedItems[0].Text : null;

            _modulesLv.BeginUpdate();
            _modulesLv.Items.Clear();

            var modules = JsModuleRegistry.Modules; // 快照
            if (modules.Count == 0)
            {
                var empty = new ListViewItem("(无模块)");
                empty.SubItems.Add(""); empty.SubItems.Add("—");
                empty.SubItems.Add("将模块目录放入 Envir\\JsScripts\\ 并包含 manifest.json");
                empty.SubItems.Add(""); empty.SubItems.Add(""); empty.SubItems.Add(""); empty.SubItems.Add("");
                _modulesLv.Items.Add(empty);
            }

            foreach (var m in modules)
            {
                var item = new ListViewItem(m.Name);
                item.SubItems.Add(m.DisplayName);
                item.SubItems.Add(m.Enabled ? "启用" : "停用");
                item.SubItems.Add(m.NpcFiles.Count.ToString());
                item.SubItems.Add(m.ItemFiles.Count.ToString());
                item.SubItems.Add(m.QuestBindings.Count.ToString());
                item.SubItems.Add(m.LastLoad.ToString("MM-dd HH:mm:ss"));
                item.SubItems.Add(m.LoadErrors.Count == 0 ? "" : string.Join("; ", m.LoadErrors));
                item.UseItemStyleForSubItems = false;
                item.ForeColor = m.Enabled ? Color.Black : Color.Gray;
                _modulesLv.Items.Add(item);

                if (selected != null && m.Name == selected) item.Selected = true;
            }

            _modulesLv.EndUpdate();
            if (_modulesLv.SelectedItems.Count == 0) { _bindLv.Items.Clear(); _bindLabel.Text = "绑定明细(点击上方模块查看)"; }
        }

        /// <summary>刷新选中模块的绑定明细(NPC接管表+物品接管表+任务挂牌表)</summary>
        private void RefreshBindings()
        {
            _bindLv.Items.Clear();
            if (_modulesLv.SelectedItems.Count == 0) return;

            string moduleName = _modulesLv.SelectedItems[0].Text;
            var module = JsModuleRegistry.Modules.Find(m => m.Name == moduleName);
            if (module == null) return;

            _bindLabel.Text = $"绑定明细 — {module.DisplayName}({module.Name}): {module.Description}";

            foreach (var kv in module.NpcFiles)
                AddBindRow("NPC", kv.Key, Path.GetFileName(kv.Value), File.Exists(kv.Value) ? "OK" : "缺文件");

            foreach (var kv in module.ItemFiles)
                AddBindRow("物品", kv.Key, Path.GetFileName(kv.Value), File.Exists(kv.Value) ? "OK" : "缺文件");

            foreach (var kv in module.QuestBindings)
                AddBindRow("任务挂牌", kv.Key, string.Join(" ", kv.Value), module.Enabled ? "OK" : "已停用");

            // 声明了但文件缺失的绑定也列出, 便于排查
            foreach (var err in module.LoadErrors)
                AddBindRow("错误", err, "", "!");
        }

        private void AddBindRow(string type, string key, string file, string status)
        {
            var row = new ListViewItem(type);
            row.SubItems.Add(key);
            row.SubItems.Add(file);
            row.SubItems.Add(status);
            if (status != "OK") row.ForeColor = Color.Firebrick;
            _bindLv.Items.Add(row);
        }

        /// <summary>刷新错误日志(只追加渲染, 数据取快照)</summary>
        private void RefreshErrors()
        {
            var errors = JsScriptHost.ErrorsSnapshot(100);
            _errList.BeginUpdate();
            _errList.Items.Clear();
            foreach (var err in errors)
                _errList.Items.Add($"{err.Time:HH:mm:ss} [{err.Script}] {err.Message}");
            if (_errList.Items.Count > 0) _errList.TopIndex = _errList.Items.Count - 1; // 滚动到最新
            _errList.EndUpdate();
        }

        // ==================================================================================
        // Tab1 按钮动作
        // ==================================================================================

        /// <summary>启用/停用选中模块: 写回manifest.json + 热重载(停用后该模块NPC/物品/任务挂牌全部下线)</summary>
        private void ToggleSelected(object sender, EventArgs e)
        {
            if (_modulesLv.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先在上方列表选择一个模块.", "脚本模块中心", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string moduleName = _modulesLv.SelectedItems[0].Text;
            var module = JsModuleRegistry.Modules.Find(m => m.Name == moduleName);
            if (module == null) return;

            bool newState = !module.Enabled;
            if (JsModuleRegistry.SetEnabled(moduleName, newState))
            {
                RefreshModules();
                MessageBox.Show($"模块 [{module.DisplayName}] 已{(newState ? "启用" : "停用")}."
                    + (newState ? $"\n接管 {module.NpcFiles.Count} 个NPC / {module.ItemFiles.Count} 个物品 / {module.QuestBindings.Count} 个NPC的任务挂牌." : "\n相关NPC/物品回退经典@@脚本, 任务挂牌同时下线."),
                    "脚本模块中心", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("操作失败: manifest.json 写入异常, 详情见模块列表'加载错误'列.", "脚本模块中心", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>打开模块根目录(目录不存在则创建, 方便首次投放模块)</summary>
        private void OpenModuleDir()
        {
            try
            {
                if (!Directory.Exists(JsModuleRegistry.Root)) Directory.CreateDirectory(JsModuleRegistry.Root);
                Process.Start(new ProcessStartInfo("explorer.exe", JsModuleRegistry.Root) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开目录失败: " + ex.Message);
            }
        }

        // ==================================================================================
        // Tab2 自定义任务
        // ==================================================================================

        /// <summary>建议下一个任务编号(EditEnvir.QuestIndex+1)</summary>
        private void SuggestQuestIndex()
        {
            try { _tbQIndex.Text = (MirEnvir.Envir.Edit.QuestIndex + 1).ToString(); }
            catch { }
        }

        /// <summary>新建任务: 写EditEnvir任务库 + 生成txt模板</summary>
        private void CreateQuest(object sender, EventArgs e)
        {
            var edit = MirEnvir.Envir.Edit;

            string name = _tbQName.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show("请填写任务名称.", "新建任务", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int index;
            if (!int.TryParse(_tbQIndex.Text.Trim(), out index) || index <= 0)
                index = edit.QuestIndex + 1;

            if (edit.QuestInfoList.Exists(q => q.Index == index))
            {
                MessageBox.Show($"任务编号 {index} 已存在, 请换一个(或清空编号自动分配).", "新建任务", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string fileName = _tbQFile.Text.Trim().Replace('/', '\\').Trim('\\');
            if (fileName.Length == 0) fileName = "自定义\\" + name;

            var info = new MirDatabase.QuestInfo
            {
                Index = index,
                Name = name,
                Group = _tbQGroup.Text.Trim(),
                FileName = fileName,
                Type = (QuestType)ParseFirst(_cmbQType.Text, 0),
                RequiredClass = (RequiredClass)ParseFirst(_cmbQClass.Text, 63),
                RequiredMinLevel = ParseDefault(_tbQMin.Text, 1),
                RequiredMaxLevel = ParseDefault(_tbQMax.Text, 65535),
                RequiredQuest = ParseDefault(_tbQReq.Text, 0),
            };

            // 1) 写任务数据库(Edit副本, 随"保存数据库"持久化)
            edit.QuestInfoList.Add(info);
            if (index > edit.QuestIndex) edit.QuestIndex = index;

            // 2) 生成任务txt模板(UTF-8无BOM, 引擎按UTF-8读取)
            string txtPath = Path.Combine(Settings.QuestPath, fileName + ".txt");
            try
            {
                string dir = Path.GetDirectoryName(txtPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                if (!File.Exists(txtPath))
                {
                    string template =
                        "; /gold}地名 /limegreen}人名\r\n" +
                        "; /Crimson}怪名 /dodgerblue}物品名\r\n" +
                        "\r\n" +
                        "[@Description]\r\n" +
                        name + "\r\n" +
                        "\r\n" +
                        "[@TaskDescription]\r\n" +
                        "(任务目标说明写这里)\r\n" +
                        "\r\n" +
                        "[@Completion]\r\n" +
                        "\r\n" +
                        "[@KillTasks]\r\n" +
                        "; 怪物名 数量 \"进度提示\"\r\n" +
                        "\r\n" +
                        "[@ItemTasks]\r\n" +
                        "; 物品名 数量 \"进度提示\"\r\n" +
                        "\r\n" +
                        "[@FlagTasks]\r\n" +
                        "; 旗标编号 \"进度提示\" (0-999)\r\n" +
                        "\r\n" +
                        "[@CarryItems]\r\n" +
                        "\r\n" +
                        "[@FixedRewards]\r\n" +
                        "; 物品名 数量\r\n" +
                        "\r\n" +
                        "[@SelectRewards]\r\n" +
                        "\r\n" +
                        "[@ExpReward]\r\n" +
                        "0\r\n" +
                        "\r\n" +
                        "[@GoldReward]\r\n" +
                        "0\r\n";
                    File.WriteAllText(txtPath, template, new System.Text.UTF8Encoding(false));
                }

                MessageBox.Show(
                    $"任务 #{index} [{name}] 已创建:\r\n" +
                    $"  数据库记录 → 保存数据库后生效\r\n" +
                    $"  任务模板   → {txtPath}\r\n\r\n" +
                    "下一步: 1.编辑txt补目标与奖励  2.到SMain保存数据库并重启  3.用下方[任务挂牌]把它挂到NPC.",
                    "新建任务", MessageBoxButtons.OK, MessageBoxIcon.Information);

                _tbQIndex.Text = (edit.QuestIndex + 1).ToString();
                _tbQName.Text = "";
                _tbQFile.Text = "";
                LoadQuestList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("任务模板写入失败: " + ex.Message, "新建任务", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>把任务挂牌写入所选模块manifest的quests段并热重载绑定表</summary>
        private void WriteQuestBinding(object sender, EventArgs e)
        {
            if (_cmbBModule.SelectedItem == null)
            {
                MessageBox.Show("请先选择模块.", "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string moduleName = _cmbBModule.SelectedItem.ToString();
            var module = JsModuleRegistry.Modules.Find(m => m.Name == moduleName);
            if (module == null) return;

            string npcKey = _tbBNpc.Text.Trim().Replace('/', '\\').Trim('\\');
            if (npcKey.Length == 0)
            {
                MessageBox.Show("请填写NPC脚本路径, 例: 昆仑\\黑暗三清\\加文", "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<int> ids = ParseIds(_tbBIds.Text);
            if (ids.Count == 0)
            {
                MessageBox.Show("请填写任务编号(正=接取 负=交付), 例: 366 -366 367", "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string manifestPath = Path.Combine(module.RootPath, "manifest.json");
            try
            {
                var options = new System.Text.Json.JsonSerializerOptions { ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true };
                JsManifest m = System.Text.Json.JsonSerializer.Deserialize<JsManifest>(File.ReadAllText(manifestPath), options);
                if (m == null)
                {
                    MessageBox.Show("manifest.json 解析失败.", "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (m.Quests == null) m.Quests = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
                m.Quests[npcKey] = ids;

                var writeOptions = new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                };
                File.WriteAllText(manifestPath, System.Text.Json.JsonSerializer.Serialize(m, writeOptions));

                JsModuleRegistry.ReloadAll(); // 绑定表热替换(线程安全)

                MessageBox.Show(
                    $"已写入 [{module.DisplayName}] manifest:\r\n  \"{npcKey}\": [{string.Join(", ", ids)}]\r\n\r\n" +
                    "游戏内GM执行 @ReloadJS 对已生成NPC即时生效(重启也自动生效).",
                    "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("写入失败: " + ex.Message, "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>读取该NPC在全部模块中的现挂牌(填回输入框便于增量修改)</summary>
        private void ReadQuestBinding(object sender, EventArgs e)
        {
            string npcKey = _tbBNpc.Text.Trim().Replace('/', '\\').Trim('\\');
            if (npcKey.Length == 0)
            {
                MessageBox.Show("请先填写NPC脚本路径.", "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var found = new List<string>();
            foreach (var m in JsModuleRegistry.Modules)
            {
                foreach (var kv in m.QuestBindings)
                {
                    if (!string.Equals(kv.Key.Replace('/', '\\').Trim('\\'), npcKey, StringComparison.OrdinalIgnoreCase)) continue;
                    found.Add($"{m.Name}: {string.Join(" ", kv.Value)}");
                }
            }

            var current = JsModuleRegistry.FindNpcQuests(npcKey);
            MessageBox.Show(
                (found.Count == 0 ? "该NPC没有任何模块挂牌.\r\n" : "各模块声明:\r\n  " + string.Join("\r\n  ", found) + "\r\n") +
                "\r\n当前生效合并结果: " + (current == null || current.Count == 0 ? "(无)" : string.Join(" ", current)),
                "任务挂牌", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>加载任务总表(运行库只读)</summary>
        private void LoadQuestList()
        {
            _questLv.BeginUpdate();
            _questLv.Items.Clear();
            try
            {
                var quests = MirEnvir.Envir.Main.QuestInfoList;
                if (quests != null)
                {
                    foreach (var q in quests)
                    {
                        var row = new ListViewItem(q.Index.ToString());
                        row.SubItems.Add(q.Name ?? "");
                        row.SubItems.Add(q.Group ?? "");
                        row.SubItems.Add(QuestTypeName(q.Type));
                        row.SubItems.Add(q.RequiredQuest.ToString());
                        row.SubItems.Add(q.FileName ?? "");
                        _questLv.Items.Add(row);
                    }
                }
            }
            catch { }
            _questLv.EndUpdate();
        }

        private static string QuestTypeName(QuestType t)
        {
            switch (t)
            {
                case QuestType.Daily: return "每日";
                case QuestType.Repeatable: return "可重复";
                case QuestType.Story: return "剧情";
                default: return "普通";
            }
        }

        private void RefreshModuleCombo()
        {
            // 下拉展开或条目无变化时跳过, 避免定时器打扰选择
            if (_cmbBModule.DroppedDown) return;
            var modules = JsModuleRegistry.Modules;
            if (_cmbBModule.Items.Count == modules.Count)
            {
                bool same = true;
                for (int i = 0; i < modules.Count; i++)
                    if (_cmbBModule.Items[i].ToString() != modules[i].Name) { same = false; break; }
                if (same) return;
            }

            string sel = _cmbBModule.SelectedItem?.ToString();
            _cmbBModule.Items.Clear();
            foreach (var m in modules)
                _cmbBModule.Items.Add(m.Name);
            if (sel != null && _cmbBModule.Items.Contains(sel)) _cmbBModule.SelectedItem = sel;
            else if (_cmbBModule.Items.Count > 0 && _cmbBModule.SelectedIndex < 0) _cmbBModule.SelectedIndex = 0;
        }

        // ==================================================================================
        // 小工具
        // ==================================================================================

        private static int ParseFirst(string s, int fallback)
        {
            int v;
            return int.TryParse((s ?? "").Split(' ')[0], out v) ? v : fallback;
        }

        private static int ParseDefault(string s, int fallback)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), out v) ? v : fallback;
        }

        private static List<int> ParseIds(string text)
        {
            var list = new List<int>();
            foreach (string part in (text ?? "").Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int v;
                if (int.TryParse(part, out v) && v != 0 && !list.Contains(v))
                    list.Add(v);
            }
            return list;
        }

        /// <summary>构造按钮的辅助方法(统一外观)</summary>
        private static Button MkBtn(string text, int x, int y, int w, EventHandler onClick)
        {
            var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, 28) };
            b.Click += onClick;
            return b;
        }

        private static Label MkLbl(Control parent, string text, int x, int y)
        {
            var l = new Label { Parent = parent, Text = text, Location = new Point(x, y), AutoSize = true };
            return l;
        }

        private static TextBox MkTb(Control parent, int x, int y, int w)
        {
            var t = new TextBox { Parent = parent, Location = new Point(x, y), Width = w };
            return t;
        }
    }
}
