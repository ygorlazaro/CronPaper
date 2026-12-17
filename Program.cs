using System;
using Gtk;
using Microsoft.Data.Sqlite;

namespace CronPaper
{
    class Program
    {
        static SqliteConnection connection;
        static Stack stack;
        static FlowBox flowBox;
        static Label counterLabel;
        static CheckButton autoToggle;
        static ComboBoxText intervalCombo;
        static ComboBoxText folderCombo;
        static System.Threading.Timer schedulerTimer;
        static int intervalMinutes = 60;
        static bool autoEnabled = false;
        static Window win;
        static Label timerStatusLabel;

        static void Main(string[] args)
        {
            Application.Init();

            // CSS Provider para foco visível e acessibilidade
            var cssProvider = new Gtk.CssProvider();
            cssProvider.LoadFromData(@"
* {
    font-family: Cantarell, sans-serif;
}
.button:focus,
.checkbutton:focus,
.comboboxentry:focus,
.entry:focus {
    border: 2px solid #0078d7;
    border-radius: 4px;
    box-shadow: 0 0 0 2px rgba(0, 120, 215, 0.3);
}
.flowboxchild:focus {
    border: 3px solid #0078d7;
    border-radius: 4px;
}
");
            Gtk.StyleContext.AddProviderForScreen(Gdk.Screen.Default, cssProvider, Gtk.StyleProviderPriority.Application);

            win = new Window("CronPaper — Gerenciador de Papéis de Parede");
            win.DefaultWidth = 900;
            win.DefaultHeight = 600;
            win.DeleteEvent += (o, args) =>
            {
                // Esconder janela em vez de sair (minimizar para tray)
                win.Hide();
                args.RetVal = true;
            };

            var vbox = new Box(Orientation.Vertical, 0);
            win.Add(vbox);

            var headerBar = new HeaderBar();
            headerBar.Title = "CronPaper";
            headerBar.ShowCloseButton = true;
            win.Titlebar = headerBar;

            var addButton = new Button("Adicionar pasta");
            addButton.Clicked += OnAddFolderClicked;
            addButton.Accessible.Name = "Adicionar pasta";
            addButton.CanFocus = true;
            headerBar.PackEnd(addButton);

            stack = new Stack();
            stack.Hexpand = true;
            stack.Vexpand = true;

            // Estado vazio
            var emptyBox = new Box(Orientation.Vertical, 0);
            emptyBox.Halign = Align.Center;
            emptyBox.Valign = Align.Center;
            var emptyLabel1 = new Label();
            emptyLabel1.Markup = "📁";
            emptyBox.PackStart(emptyLabel1, false, false, 0);
            var emptyLabel2 = new Label();
            emptyLabel2.Text = "Nenhuma pasta cadastrada";
            emptyLabel2.Halign = Align.Center;
            emptyBox.PackStart(emptyLabel2, false, false, 0);
            var emptyLabel3 = new Label();
            emptyLabel3.Text = "Clique em “Adicionar pasta” para começar";
            emptyLabel3.Halign = Align.Center;
            emptyBox.PackStart(emptyLabel3, false, false, 0);
            stack.AddNamed(emptyBox, "empty");

            // Estado carregando
            var loadingBox = new Box(Orientation.Vertical, 0);
            loadingBox.Halign = Align.Center;
            loadingBox.Valign = Align.Center;
            loadingBox.PackStart(new Spinner { Valign = Align.Center, Halign = Align.Center, Active = true }, false, false, 0);
            var loadingLabel = new Label();
            loadingLabel.Text = "Escaneando pasta…";
            loadingLabel.Halign = Align.Center;
            loadingBox.PackStart(loadingLabel, false, false, 0);
            stack.AddNamed(loadingBox, "loading");

            // Estado zero resultados
            var zeroBox = new Box(Orientation.Vertical, 0);
            zeroBox.Halign = Align.Center;
            zeroBox.Valign = Align.Center;
            var zeroLabel1 = new Label();
            zeroLabel1.Markup = "🔍";
            zeroBox.PackStart(zeroLabel1, false, false, 0);
            var zeroLabel2 = new Label();
            zeroLabel2.Text = "Nenhuma imagem encontrada";
            zeroLabel2.Halign = Align.Center;
            zeroBox.PackStart(zeroLabel2, false, false, 0);
            var zeroLabel3 = new Label();
            zeroLabel3.Text = "Ajuste os filtros ou adicione outra pasta";
            zeroLabel3.Halign = Align.Center;
            zeroBox.PackStart(zeroLabel3, false, false, 0);
            stack.AddNamed(zeroBox, "zero_results");

            // Estado erro
            var errorBox = new Box(Orientation.Vertical, 0);
            errorBox.Halign = Align.Center;
            errorBox.Valign = Align.Center;
            var errorLabel1 = new Label();
            errorLabel1.Markup = "⚠️";
            errorBox.PackStart(errorLabel1, false, false, 0);
            var errorLabel2 = new Label();
            errorLabel2.Text = "Erro ao acessar pasta";
            errorLabel2.Halign = Align.Center;
            errorBox.PackStart(errorLabel2, false, false, 0);
            stack.AddNamed(errorBox, "error");

            // Área principal com grade de miniaturas
            flowBox = new FlowBox();
            flowBox.Hexpand = true;
            flowBox.Vexpand = true;
            flowBox.ColumnSpacing = 8;
            flowBox.RowSpacing = 8;
            flowBox.MaxChildrenPerLine = 5;
            flowBox.MinChildrenPerLine = 1;
            flowBox.Homogeneous = false;

            var scrolled = new ScrolledWindow();
            scrolled.Hexpand = true;
            scrolled.Vexpand = true;
            scrolled.ShadowType = ShadowType.None;
            scrolled.Add(flowBox);
            stack.AddNamed(scrolled, "normal");

            vbox.PackStart(stack, true, true, 0);

            // Barra inferior
            var bottomBox = new Box(Orientation.Horizontal, 0);
            bottomBox.Hexpand = true;
            bottomBox.MarginTop = 12;
            bottomBox.MarginBottom = 12;
            bottomBox.MarginStart = 16;
            bottomBox.MarginEnd = 16;
            vbox.PackStart(bottomBox, false, false, 0);

            counterLabel = new Label();
            counterLabel.Text = "0 imagens selecionadas";
            counterLabel.Halign = Align.Start;
            bottomBox.PackStart(counterLabel, true, true, 0);

            var selectAllButton = new Button("Selecionar todas");
            selectAllButton.Halign = Align.End;
            selectAllButton.Clicked += OnSelectAllClicked;
            selectAllButton.Accessible.Name = "Selecionar todas";
            selectAllButton.CanFocus = true;
            bottomBox.PackStart(selectAllButton, false, false, 0);

            var clearButton = new Button("Limpar seleção");
            clearButton.Halign = Align.End;
            clearButton.Clicked += OnClearSelectionClicked;
            clearButton.Accessible.Name = "Limpar seleção";
            clearButton.CanFocus = true;
            bottomBox.PackStart(clearButton, false, false, 0);

            // Separador visual
            var separator = new Separator(Orientation.Vertical);
            bottomBox.PackStart(separator, false, false, 12);

            // Toggle troca automática
            autoToggle = new CheckButton();
            autoToggle.Label = "Troca automática";
            autoToggle.Valign = Align.Center;
            autoToggle.MarginEnd = 8;
            autoToggle.Toggled += OnAutoToggleToggled;
            autoToggle.Accessible.Name = "Troca automática";
            autoToggle.CanFocus = true;
            bottomBox.PackStart(autoToggle, false, false, 0);

            // Indicador visual de status do timer
            timerStatusLabel = new Label();
            timerStatusLabel.Text = autoEnabled ? "● ATIVO" : "○ INATIVO";
            timerStatusLabel.Halign = Align.Start;
            bottomBox.PackStart(timerStatusLabel, false, false, 0);

            // Seletor de intervalo
            intervalCombo = new ComboBoxText();
            intervalCombo.Sensitive = false;
            intervalCombo.Valign = Align.Center;
            intervalCombo.MarginStart = 8;
            intervalCombo.MarginEnd = 8;
            intervalCombo.Accessible.Name = "Intervalo de troca automática";
            intervalCombo.CanFocus = true;
            intervalCombo.AppendText("1 min");
            intervalCombo.AppendText("15 min");
            intervalCombo.AppendText("30 min");
            intervalCombo.AppendText("60 min");
            intervalCombo.AppendText("120 min");
            intervalCombo.AppendText("240 min");
            intervalCombo.AppendText("6 h");
            intervalCombo.AppendText("12 h");
            intervalCombo.AppendText("24 h");
            intervalCombo.Active = 0;
            intervalCombo.Changed += OnIntervalChanged;
            bottomBox.PackStart(intervalCombo, false, false, 0);

            // Separador visual antes dos botões de controle do cron
            var separator2 = new Separator(Orientation.Vertical);
            bottomBox.PackStart(separator2, false, false, 12);

            // Botões de controle do scheduler
            var startButton = new Button("Iniciar");
            startButton.Halign = Align.Center;
            startButton.Clicked += OnStartSchedulerClicked;
            startButton.Accessible.Name = "Iniciar troca automática";
            startButton.CanFocus = true;
            bottomBox.PackStart(startButton, false, false, 0);

            var pauseButton = new Button("Pausar");
            pauseButton.Halign = Align.Center;
            pauseButton.Clicked += OnPauseSchedulerClicked;
            pauseButton.Accessible.Name = "Pausar troca automática";
            pauseButton.CanFocus = true;
            bottomBox.PackStart(pauseButton, false, false, 0);

            var forceButton = new Button("Forçar Aleatório");
            forceButton.Halign = Align.Center;
            forceButton.Clicked += OnForceRandomClicked;
            forceButton.Accessible.Name = "Forçar aleatório agora";
            forceButton.CanFocus = true;
            bottomBox.PackStart(forceButton, false, false, 0);

            // Botão de refresh para buscar imagens novas na pasta selecionada
            var refreshButton = new Button("Atualizar");
            refreshButton.Halign = Align.Center;
            refreshButton.Clicked += OnRefreshClicked;
            refreshButton.Accessible.Name = "Atualizar imagens da pasta selecionada";
            refreshButton.CanFocus = true;
            bottomBox.PackStart(refreshButton, false, false, 0);

            // Separador antes da lista de pastas
            var separator3 = new Separator(Orientation.Vertical);
            bottomBox.PackStart(separator3, false, false, 12);

            // Lista de pastas cadastradas
            folderCombo = new ComboBoxText();
            folderCombo.Halign = Align.Center;
            folderCombo.Valign = Align.Center;
            folderCombo.MarginStart = 8;
            folderCombo.MarginEnd = 8;
            folderCombo.Accessible.Name = "Pastas cadastradas";
            folderCombo.CanFocus = true;
            bottomBox.PackStart(folderCombo, false, false, 0);

            var removeFolderButton = new Button("Remover pasta");
            removeFolderButton.Halign = Align.Center;
            removeFolderButton.Clicked += (sender, e) =>
            {
                var selected = folderCombo.ActiveText;
                if (string.IsNullOrEmpty(selected)) return;

                var confirmDialog = new MessageDialog(
                    win,
                    DialogFlags.Modal,
                    MessageType.Question,
                    ButtonsType.YesNo,
                    $"Remover pasta?\nTem certeza que deseja remover a pasta \"{selected}\" e todas as suas imagens?"
                );
                var result = confirmDialog.Run();
                confirmDialog.Destroy();

                if (result == (int)ResponseType.Yes)
                {
                    // Remover imagens desta pasta do banco
                    using var deleteImagesCmd = connection.CreateCommand();
                    deleteImagesCmd.CommandText = "DELETE FROM selected_images WHERE folder_path = $folderPath";
                    deleteImagesCmd.Parameters.AddWithValue("$folderPath", selected);
                    deleteImagesCmd.ExecuteNonQuery();

                    // Remover pasta da watched_folders
                    using var deleteFolderCmd = connection.CreateCommand();
                    deleteFolderCmd.CommandText = "DELETE FROM watched_folders WHERE folder_path = $folderPath";
                    deleteFolderCmd.Parameters.AddWithValue("$folderPath", selected);
                    deleteFolderCmd.ExecuteNonQuery();

                    // Atualizar UI
                    var activeImages = GetActiveImagesFromDb();
                    if (activeImages.Count > 0)
                        SetStackChild("normal");
                    else
                        SetStackChild("empty");

                    counterLabel.Text = activeImages.Count + " imagens selecionadas";
                    PopulateThumbnails(GetAllImagesWithState());
                    flowBox.SetSizeRequest(0, 0);

                    // Recarregar combo de pastas
                    LoadFolderCombo(folderCombo);
                }
            };
            removeFolderButton.Accessible.Name = "Remover pasta cadastrada";
            removeFolderButton.CanFocus = true;
            bottomBox.PackStart(removeFolderButton, false, false, 0);

            win.ShowAll();

            // StatusIcon (tray) — minimizar para tray em vez de sair
            // Usando ícone do sistema como fallback; substituir por ícone .png do app quando disponível
            var trayIcon = new StatusIcon(Stock.DialogWarning);
            trayIcon.Title = "CronPaper";
            trayIcon.Visible = true;

            // Menu de contexto do tray
            var trayMenu = new Menu();
            var showItem = new MenuItem("Mostrar");
            showItem.Activated += (sender, e) =>
            {
                win.Show();
                win.Present();
            };
            var quitItem = new MenuItem("Sair");
            quitItem.Activated += (sender, e) =>
            {
                StopScheduler();
                Application.Quit();
            };
            trayMenu.Add(showItem);
            trayMenu.Add(quitItem);
            trayMenu.ShowAll();

            trayIcon.PopupMenu += (sender, e) =>
            {
                trayMenu.Popup();
            };

            InitDatabase();
            LoadSettings();

            // Restaurar pastas assistidas entre sessões
            RestoreWatchedFolders();

            // Trocar wallpaper automaticamente na primeira inicialização se auto estiver ativo
            if (autoEnabled && GetActiveImagesFromDb().Count > 0)
            {
                GLib.Idle.Add(() =>
                {
                    ExecuteTick();
                    return false;
                });
            }

            Application.Run();

            connection.Close();
        }

        static void InitDatabase()
        {
            var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appDir = System.IO.Path.Combine(xdgDataHome, "cronpaper");
            System.IO.Directory.CreateDirectory(appDir);
            var dbPath = System.IO.Path.Combine(appDir, "cronpaper.db");

            connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();

            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS selected_images (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    file_path TEXT NOT NULL UNIQUE,
    folder_path TEXT NOT NULL,
    file_name TEXT NOT NULL,
    file_size_bytes INTEGER NOT NULL,
    width_px INTEGER NOT NULL,
    height_px INTEGER NOT NULL,
    aspect_ratio TEXT NOT NULL,
    orientation TEXT NOT NULL,
    created_at TEXT NOT NULL,
    is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS app_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS wallpaper_log (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    executed_at TEXT NOT NULL,
    image_path TEXT NOT NULL,
    success INTEGER NOT NULL,
    error_message TEXT
);

CREATE TABLE IF NOT EXISTS watched_folders (
    folder_path TEXT PRIMARY KEY,
    added_at TEXT NOT NULL
);
";
            cmd.ExecuteNonQuery();

        }

        static void LoadSettings()
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT key, value FROM app_settings";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var key = reader.GetString(0);
                var value = reader.GetString(1);
                if (key == "wallpaper_auto_enabled")
                    autoEnabled = value == "1";
                else if (key == "wallpaper_interval_minutes")
                    intervalMinutes = int.Parse(value);
            }

            autoToggle.Active = autoEnabled;
            UpdateTimerStatusLabel();
            // Calcular índice do intervalo
            var intervalOptions = new[] { "1", "15", "30", "60", "120", "240", "360", "720", "1440" };
            var index = Array.IndexOf(intervalOptions, intervalMinutes.ToString());
            if (index >= 0)
                intervalCombo.Active = index;

            if (autoEnabled)
                StartScheduler();
        }

        static void SaveSetting(string key, string value)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO app_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = $value";
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$value", value);
            cmd.ExecuteNonQuery();
        }

        static void SetStackChild(string name)
        {
            stack.VisibleChildName = name;
            stack.QueueDraw();
        }

        static void UpdateUiState()
        {
            var activeImages = GetActiveImagesFromDb();
            if (activeImages.Count > 0)
                SetStackChild("normal");
            else
                SetStackChild("empty");

            counterLabel.Text = activeImages.Count + " imagens selecionadas";
            PopulateThumbnails(GetAllImagesWithState());
            flowBox.SetSizeRequest(0, 0);
        }

        static System.Collections.Generic.List<(string filePath, bool isActive)> GetAllImagesWithState()
        {
            var images = new System.Collections.Generic.List<(string, bool)>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT file_path, is_active FROM selected_images ORDER BY folder_path, created_at";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                images.Add((reader.GetString(0), reader.GetInt32(1) == 1));
            return images;
        }

        static System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(string filePath, bool isActive)>> GetImagesGroupedByFolder()
        {
            var grouped = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(string, bool)>>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT file_path, is_active, folder_path FROM selected_images ORDER BY folder_path, created_at";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var filePath = reader.GetString(0);
                var isActive = reader.GetInt32(1) == 1;
                var folderPath = reader.GetString(2);
                if (!grouped.ContainsKey(folderPath))
                    grouped[folderPath] = new System.Collections.Generic.List<(string, bool)>();
                grouped[folderPath].Add((filePath, isActive));
            }
            return grouped;
        }

        static System.Collections.Generic.List<string> GetActiveImagesFromDb()
        {
            var images = new System.Collections.Generic.List<string>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT file_path FROM selected_images WHERE is_active = 1 ORDER BY created_at";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                images.Add(reader.GetString(0));
            return images;
        }

        static void PopulateThumbnails(System.Collections.Generic.List<(string filePath, bool isActive)> images)
        {
            var grouped = images.GroupBy(img => {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT folder_path FROM selected_images WHERE file_path = $filePath";
                cmd.Parameters.AddWithValue("$filePath", img.filePath);
                var result = cmd.ExecuteScalar();
                return result != null ? result.ToString() : "Outras";
            }).ToList();

            foreach (var child in flowBox.Children)
                flowBox.Remove(child);

            foreach (var group in grouped)
            {
                // Separador visual com nome da pasta
                var separatorLabel = new Label();
                separatorLabel.Markup = $"<b>📁 {System.IO.Path.GetFileName(group.Key)}</b> ({group.Count()} imagens)";
                separatorLabel.Halign = Align.Start;
                separatorLabel.MarginTop = 8;
                separatorLabel.MarginBottom = 4;
                separatorLabel.MarginStart = 4;
                separatorLabel.Xalign = 0;

                var separatorChild = new Gtk.FlowBoxChild();
                separatorChild.Add(separatorLabel);
                separatorChild.ShowAll();
                flowBox.Add(separatorChild);

                foreach (var (filePath, isActive) in group)
                {
                    Gdk.Pixbuf pixbuf = null;
                    try
                    {
                        pixbuf = new Gdk.Pixbuf(filePath, 160, 160, true);
                    }
                    catch
                    {
                        pixbuf = null;
                    }

                    var imageWidget = pixbuf != null ? new Gtk.Image(pixbuf) : new Gtk.Image(Gtk.Stock.DialogWarning, Gtk.IconSize.Dialog);

                    var check = new Gtk.CheckButton(System.IO.Path.GetFileName(filePath));
                    check.Halign = Align.Center;
                    check.Active = isActive;
                    check.Accessible.Name = "Selecionar " + System.IO.Path.GetFileName(filePath);
                    check.CanFocus = true;
                    check.Toggled += (sender, e) => OnImageToggled(check, filePath);

                    var box = new Gtk.Box(Orientation.Vertical, 4);
                    box.Halign = Align.Center;
                    box.PackStart(imageWidget, false, false, 0);
                    box.PackStart(check, false, false, 0);

                    var flowboxChild = new Gtk.FlowBoxChild();
                    var boxFrame = new Gtk.Frame();
                    boxFrame.ShadowType = ShadowType.Out;
                    boxFrame.Add(box);
                    flowboxChild.Add(boxFrame);
                    flowboxChild.SetSizeRequest(120, 160);
                    flowboxChild.ShowAll();
                    flowBox.Add(flowboxChild);
                }
            }

            flowBox.ShowAll();
            flowBox.QueueDraw();
        }

        static void OnImageToggled(Gtk.CheckButton check, string filePath)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE selected_images SET is_active = $active WHERE file_path = $filePath";
            cmd.Parameters.AddWithValue("$active", check.Active ? 1 : 0);
            cmd.Parameters.AddWithValue("$filePath", filePath);
            cmd.ExecuteNonQuery();

            var activeImages = GetActiveImagesFromDb();
            counterLabel.Text = activeImages.Count + " imagens selecionadas";
        }

        static void UpdateAllCheckboxes(bool active)
        {
            foreach (var child in flowBox.Children)
            {
                if (child is Gtk.FlowBoxChild flowBoxChild)
                {
                    foreach (var widget in flowBoxChild.Children)
                    {
                        if (widget is Gtk.Frame frame)
                        {
                            foreach (var inner in frame.Children)
                            {
                                if (inner is Gtk.Box box)
                                {
                                    foreach (var item in box.Children)
                                    {
                                        if (item is Gtk.CheckButton cb)
                                        {
                                            cb.Active = active;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        static void OnSelectAllClicked(object o, EventArgs args)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE selected_images SET is_active = 1";
            cmd.ExecuteNonQuery();

            UpdateAllCheckboxes(true);

            var activeImages = GetActiveImagesFromDb();
            counterLabel.Text = activeImages.Count + " imagens selecionadas";
        }

        static void OnClearSelectionClicked(object o, EventArgs args)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE selected_images SET is_active = 0";
            cmd.ExecuteNonQuery();

            UpdateAllCheckboxes(false);

            counterLabel.Text = "0 imagens selecionadas";
        }

        static void OnAutoToggleToggled(object o, EventArgs args)
        {
            autoEnabled = autoToggle.Active;
            SaveSetting("wallpaper_auto_enabled", autoEnabled ? "1" : "0");
            intervalCombo.Sensitive = autoEnabled;

            if (autoEnabled)
                StartScheduler();
            else
                StopScheduler();

            UpdateTimerStatusLabel();
        }

        static void OnIntervalChanged(object o, EventArgs args)
        {
            var intervalOptions = new[] { "1", "15", "30", "60", "120", "240", "360", "720", "1440" };
            var index = intervalCombo.Active;
            if (index >= 0 && index < intervalOptions.Length)
            {
                intervalMinutes = int.Parse(intervalOptions[index]);
                SaveSetting("wallpaper_interval_minutes", intervalMinutes.ToString());

                if (autoEnabled)
                {
                    StopScheduler();
                    StartScheduler();
                }
            }
        }

        static void OnStartSchedulerClicked(object o, EventArgs args)
        {
            var activeImages = GetActiveImagesFromDb();
            if (activeImages.Count == 0)
            {
                // Não há imagens para selecionar, não faz nada ou mostra feedback
                return;
            }
            autoEnabled = true;
            autoToggle.Active = true;
            SaveSetting("wallpaper_auto_enabled", "1");
            intervalCombo.Sensitive = true;
            StartScheduler();
            UpdateTimerStatusLabel();
        }

        static void OnPauseSchedulerClicked(object o, EventArgs args)
        {
            autoEnabled = false;
            autoToggle.Active = false;
            SaveSetting("wallpaper_auto_enabled", "0");
            intervalCombo.Sensitive = false;
            StopScheduler();
            UpdateTimerStatusLabel();
        }

        static void OnForceRandomClicked(object o, EventArgs args)
        {
            ExecuteTick();
        }

        static void StartScheduler()
        {
            StopScheduler();
            schedulerTimer = new System.Threading.Timer(_ => ExecuteTick(), null, TimeSpan.FromMinutes(intervalMinutes), TimeSpan.FromMinutes(intervalMinutes));
        }

        static void StopScheduler()
        {
            schedulerTimer?.Dispose();
            schedulerTimer = null;
        }

        static void UpdateTimerStatusLabel()
        {
            if (timerStatusLabel != null)
                timerStatusLabel.Text = autoEnabled ? "● ATIVO" : "○ INATIVO";
        }

        static void ExecuteTick()
        {
            try
            {
                var activeImages = GetActiveImagesFromDb();
                if (activeImages.Count == 0) return;

                var random = new Random();
                var selected = activeImages[random.Next(activeImages.Count)];

                var success = SetWallpaper(selected, out var error);

                if (success)
                {
                    Console.Beep();
                    Console.WriteLine("Wallpaper trocado: " + selected + " (sucesso=" + success + ")");
                    // Notificação GNOME
                    var notifyProc = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "notify-send",
                        Arguments = "CronPaper \"Papel de parede alterado: " + System.IO.Path.GetFileName(selected) + "\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var notifyProcess = System.Diagnostics.Process.Start(notifyProc);
                }
                else
                {
                    Console.Beep();
                    Console.WriteLine("Erro ao trocar wallpaper: " + error);
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = @"
INSERT INTO wallpaper_log (executed_at, image_path, success, error_message)
VALUES ($executedAt, $imagePath, $success, $errorMessage)";
                cmd.Parameters.AddWithValue("$executedAt", DateTime.Now.ToString("o"));
                cmd.Parameters.AddWithValue("$imagePath", selected);
                cmd.Parameters.AddWithValue("$success", success ? 1 : 0);
                cmd.Parameters.AddWithValue("$errorMessage", (object?)error ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Erro no scheduler: " + ex.Message);
            }
        }

        static bool SetWallpaper(string imagePath, out string? error)
        {
            error = null;
            try
            {
                var uri = "file://" + imagePath;

                var psi1 = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "gsettings",
                    Arguments = $"set org.gnome.desktop.background picture-uri \"{uri}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc1 = System.Diagnostics.Process.Start(psi1);
                proc1.WaitForExit(10000);
                if (proc1.ExitCode != 0)
                {
                    error = proc1.StandardError.ReadToEnd().Trim();
                    return false;
                }

                var psi2 = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "gsettings",
                    Arguments = $"set org.gnome.desktop.background picture-uri-dark \"{uri}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc2 = System.Diagnostics.Process.Start(psi2);
                proc2.WaitForExit(10000);
                if (proc2.ExitCode != 0)
                {
                    error = proc2.StandardError.ReadToEnd().Trim();
                    return false;
                }

                // Definir picture-options = stretched (esticar para preencher a tela)
                var psi3 = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "gsettings",
                    Arguments = "set org.gnome.desktop.background picture-options stretched",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc3 = System.Diagnostics.Process.Start(psi3);
                proc3.WaitForExit(10000);
                if (proc3.ExitCode != 0)
                {
                    error = proc3.StandardError.ReadToEnd().Trim();
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static void OnAddFolderClicked(object o, EventArgs args)
        {
            var dialog = new FileChooserDialog(
                "Selecionar pasta de papéis de parede",
                null,
                FileChooserAction.SelectFolder,
                "Cancelar", ResponseType.Cancel,
                "Selecionar", ResponseType.Ok
            );
            dialog.SetCurrentFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));

            if (dialog.Run() == (int)ResponseType.Ok)
            {
                var folderPath = dialog.Filename;
                dialog.Destroy();

                // Verificar se pasta já foi adicionada (não permitir duplicata)
                using var checkCmd = connection.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(1) FROM watched_folders WHERE folder_path = $folderPath";
                checkCmd.Parameters.AddWithValue("$folderPath", folderPath);
                var alreadyExists = Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;

                if (alreadyExists)
                {
                    var dupDialog = new MessageDialog(
                        win,
                        DialogFlags.Modal,
                        MessageType.Warning,
                        ButtonsType.Ok,
                        "Pasta já cadastrada\nEsta pasta já foi adicionada anteriormente."
                    );
                    dupDialog.Run();
                    dupDialog.Destroy();
                    return;
                }

                // Perguntar sobre busca recursiva
                var recDialog = new MessageDialog(
                    win,
                    DialogFlags.Modal,
                    MessageType.Question,
                    ButtonsType.YesNo,
                    "Buscar imagens em subpastas?\nDeseja incluir imagens de subpastas da pasta selecionada?"
                );
                var recResult = recDialog.Run();
                recDialog.Destroy();
                bool recursive = recResult == (int)ResponseType.Yes;

                ScanFolder(folderPath, recursive);
            }
            else
            {
                dialog.Destroy();
            }
        }

        static void OnRefreshClicked(object o, EventArgs args)
        {
            var selectedFolder = folderCombo.ActiveText;
            if (string.IsNullOrEmpty(selectedFolder))
            {
                var infoDialog = new MessageDialog(
                    win,
                    DialogFlags.Modal,
                    MessageType.Info,
                    ButtonsType.Ok,
                    "Nenhuma pasta selecionada\nSelecione uma pasta na lista para atualizar."
                );
                infoDialog.Run();
                infoDialog.Destroy();
                return;
            }

            SetStackChild("loading");
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var images = Scanner.ScanFolder(selectedFolder, true);

                    foreach (var file in images)
                    {
                        var fi = new System.IO.FileInfo(file);
                        using var cmd = connection.CreateCommand();
                        cmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE file_path = $filePath";
                        cmd.Parameters.AddWithValue("$filePath", file);
                        var exists = Convert.ToInt32(cmd.ExecuteScalar()) > 0;

                        if (!exists)
                        {
                            using var insertCmd = connection.CreateCommand();
                            insertCmd.CommandText = @"
INSERT INTO selected_images (file_path, folder_path, file_name, file_size_bytes,
width_px, height_px, aspect_ratio, orientation, created_at, is_active)
VALUES ($filePath, $folderPath, $fileName, $fileSizeBytes,
$widthPx, $heightPx, $aspectRatio, $orientation, $createdAt, 1)";
                            insertCmd.Parameters.AddWithValue("$filePath", file);
                            insertCmd.Parameters.AddWithValue("$folderPath", selectedFolder);
                            insertCmd.Parameters.AddWithValue("$fileName", System.IO.Path.GetFileName(file));
                            insertCmd.Parameters.AddWithValue("$fileSizeBytes", fi.Length);
                            insertCmd.Parameters.AddWithValue("$widthPx", 160);
                            insertCmd.Parameters.AddWithValue("$heightPx", 160);
                            insertCmd.Parameters.AddWithValue("$aspectRatio", "1:1");
                            insertCmd.Parameters.AddWithValue("$orientation", "landscape");
                            insertCmd.Parameters.AddWithValue("$createdAt", DateTime.Now.ToString("o"));
                            insertCmd.ExecuteNonQuery();
                        }
                        // Se já existe, não tocar em is_active
                    }

                    // Atualizar added_at da pasta
                    using var saveFolderCmd = connection.CreateCommand();
                    saveFolderCmd.CommandText = @"
INSERT INTO watched_folders (folder_path, added_at) VALUES ($folderPath, $addedAt)
ON CONFLICT(folder_path) DO UPDATE SET added_at = $addedAt";
                    saveFolderCmd.Parameters.AddWithValue("$folderPath", selectedFolder);
                    saveFolderCmd.Parameters.AddWithValue("$addedAt", DateTime.Now.ToString("o"));
                    saveFolderCmd.ExecuteNonQuery();

                    GLib.Idle.Add(() =>
                    {
                        if (images.Count == 0)
                            SetStackChild("zero_results");
                        else
                            SetStackChild("normal");

                        stack.ShowAll();
                        stack.QueueDraw();
                        UpdateUiState();
                        LoadFolderCombo(folderCombo);
                        return false;
                    });
                }
                catch
                {
                    GLib.Idle.Add(() =>
                    {
                        SetStackChild("error");
                        return false;
                    });
                }
            });
        }

        static void RestoreWatchedFolders()
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT folder_path FROM watched_folders ORDER BY added_at";
            using var reader = cmd.ExecuteReader();
            var folders = new List<string>();
            while (reader.Read())
                folders.Add(reader.GetString(0));

            if (folders.Count > 0)
            {
                // Mostrar loader de restauração
                var restoreDialog = new MessageDialog(
                    win,
                    DialogFlags.Modal,
                    MessageType.Info,
                    ButtonsType.None,
                    "Restaurando sessão…\nCarregando pastas e imagens selecionadas."
                );
                restoreDialog.Show();

                GLib.Idle.Add(() =>
                {
                    // Escanear cada pasta restaurada para adicionar imagens ao banco
                    foreach (var folder in folders)
                    {
                        try
                        {
                            var images = Scanner.ScanFolder(folder);
                            foreach (var file in images)
                            {
                                var fi = new System.IO.FileInfo(file);
                                using var existsCmd = connection.CreateCommand();
                                existsCmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE file_path = $filePath";
                                existsCmd.Parameters.AddWithValue("$filePath", file);
                                var exists = Convert.ToInt32(existsCmd.ExecuteScalar()) > 0;

                                if (!exists)
                                {
                                    using var insertCmd = connection.CreateCommand();
                                    insertCmd.CommandText = @"
INSERT INTO selected_images (file_path, folder_path, file_name, file_size_bytes,
width_px, height_px, aspect_ratio, orientation, created_at, is_active)
VALUES ($filePath, $folderPath, $fileName, $fileSizeBytes,
$widthPx, $heightPx, $aspectRatio, $orientation, $createdAt, 1)";
                                    insertCmd.Parameters.AddWithValue("$filePath", file);
                                    insertCmd.Parameters.AddWithValue("$folderPath", folder);
                                    insertCmd.Parameters.AddWithValue("$fileName", System.IO.Path.GetFileName(file));
                                    insertCmd.Parameters.AddWithValue("$fileSizeBytes", fi.Length);
                                    insertCmd.Parameters.AddWithValue("$widthPx", 160);
                                    insertCmd.Parameters.AddWithValue("$heightPx", 160);
                                    insertCmd.Parameters.AddWithValue("$aspectRatio", "1:1");
                                    insertCmd.Parameters.AddWithValue("$orientation", "landscape");
                                    insertCmd.Parameters.AddWithValue("$createdAt", DateTime.Now.ToString("o"));
                                    insertCmd.ExecuteNonQuery();
                                }
                                // else: imagem já existe, manter is_active como está no banco
                            }
                        }
                        catch
                        {
                            // Ignorar erros de pasta inacessível na restauração
                        }
                    }

                    // Salvar pasta como assistida para persistência entre sessões
                    foreach (var folder in folders)
                    {
                        using var saveFolderCmd = connection.CreateCommand();
                        saveFolderCmd.CommandText = @"
INSERT INTO watched_folders (folder_path, added_at) VALUES ($folderPath, $addedAt)
ON CONFLICT(folder_path) DO UPDATE SET added_at = $addedAt";
                        saveFolderCmd.Parameters.AddWithValue("$folderPath", folder);
                        saveFolderCmd.Parameters.AddWithValue("$addedAt", DateTime.Now.ToString("o"));
                        saveFolderCmd.ExecuteNonQuery();
                    }

                    SetStackChild("normal");
                    stack.ShowAll();
                    stack.QueueDraw();
                    UpdateUiState();
                    LoadFolderCombo(folderCombo);
                    restoreDialog.Destroy();
                    return false;
                });
            }

            LoadFolderCombo(folderCombo);
        }

        static void LoadFolderCombo(ComboBoxText combo)
        {
            combo.RemoveAll();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT folder_path FROM watched_folders ORDER BY added_at";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                combo.AppendText(reader.GetString(0));
        }

        static void ScanFolder(string folderPath, bool recursive = true)
        {
            SetStackChild("loading");

            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var images = Scanner.ScanFolder(folderPath);

                    foreach (var file in images)
                    {
                        var fi = new System.IO.FileInfo(file);
                        using var cmd = connection.CreateCommand();
                        cmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE file_path = $filePath";
                        cmd.Parameters.AddWithValue("$filePath", file);
                        var exists = Convert.ToInt32(cmd.ExecuteScalar()) > 0;

                        if (!exists)
                        {
                            using var insertCmd = connection.CreateCommand();
                            insertCmd.CommandText = @"
INSERT INTO selected_images (file_path, folder_path, file_name, file_size_bytes,
width_px, height_px, aspect_ratio, orientation, created_at, is_active)
VALUES ($filePath, $folderPath, $fileName, $fileSizeBytes,
$widthPx, $heightPx, $aspectRatio, $orientation, $createdAt, 1)";
                            insertCmd.Parameters.AddWithValue("$filePath", file);
                            insertCmd.Parameters.AddWithValue("$folderPath", folderPath);
                            insertCmd.Parameters.AddWithValue("$fileName", System.IO.Path.GetFileName(file));
                            insertCmd.Parameters.AddWithValue("$fileSizeBytes", fi.Length);
                            insertCmd.Parameters.AddWithValue("$widthPx", 160);
                            insertCmd.Parameters.AddWithValue("$heightPx", 160);
                            insertCmd.Parameters.AddWithValue("$aspectRatio", "1:1");
                            insertCmd.Parameters.AddWithValue("$orientation", "landscape");
                            insertCmd.Parameters.AddWithValue("$createdAt", DateTime.Now.ToString("o"));
                            insertCmd.ExecuteNonQuery();
                        }
                        else
                        {
                            // Não tocar em is_active: manter o estado atual da imagem
                            // (se estava desmarcada, continua desmarcada)
                        }
                    }

                    // Salvar pasta como assistida para persistência entre sessões
                    using var saveFolderCmd = connection.CreateCommand();
                    saveFolderCmd.CommandText = @"
INSERT INTO watched_folders (folder_path, added_at) VALUES ($folderPath, $addedAt)
ON CONFLICT(folder_path) DO UPDATE SET added_at = $addedAt";
                    saveFolderCmd.Parameters.AddWithValue("$folderPath", folderPath);
                    saveFolderCmd.Parameters.AddWithValue("$addedAt", DateTime.Now.ToString("o"));
                    saveFolderCmd.ExecuteNonQuery();

                    GLib.Idle.Add(() =>
                    {
                        if (images.Count == 0)
                            SetStackChild("zero_results");
                        else
                            SetStackChild("normal");

                        stack.ShowAll();
                        stack.QueueDraw();
                        UpdateUiState();
                        LoadFolderCombo(folderCombo);
                        return false;
                    });
                }
                catch
                {
                    GLib.Idle.Add(() =>
                    {
                        SetStackChild("error");
                        return false;
                    });
                }
            });
        }
    }
}
