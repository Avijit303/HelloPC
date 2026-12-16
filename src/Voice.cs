using System;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using System.Speech.Recognition;
using Microsoft.Win32;
using System.Runtime.InteropServices;

class Voice : Form
{
    const string key = @"Software\Microsoft\Windows\CurrentVersion\Run", title = "Hello PC";
    Profile profile;
    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HelloPC");
    string config
    {
        get
        {
            return Path.Combine(folder, "commands.txt");
        }
    }

    static string sample = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "commands.txt");
    TextBox search = new TextBox();
    NotifyIcon tray = new NotifyIcon();
    DateTime next;
    readonly VoiceOrb orb = new VoiceOrb();
    SpeechRecognitionEngine engine;
    Label status = new Label(), last = new Label();
    Button listen = new Button();
    ListBox list = new ListBox();
    CheckBox startup = new CheckBox();
    [DllImport("user32.dll")]
    static extern void keybd_event(byte k, byte scan, uint flags, UIntPtr extra);
    void Media(byte k)
    {
        keybd_event(k, 0, 0, UIntPtr.Zero);
        keybd_event(k, 0, 2, UIntPtr.Zero);
    }

    void Open(string name, string path)
    {
        if (!profile.Actions.ContainsKey("open " + name))
            profile.Add("open " + name, path, () => Process.Start(path));
    }

    void Setup(string[] lines)
    {
        profile = new Profile();
        Open("calculator", "calc.exe");
        Open("notepad", "notepad.exe");
        Open("paint", "mspaint.exe");
        Open("files", "explorer.exe");
        Open("settings", "ms-settings:");
        Open("documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        Open("downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        foreach (var dir in new[]
        {
            Environment.SpecialFolder.CommonPrograms,
            Environment.SpecialFolder.Programs
        }

        )
        {
            try
            {
                foreach (string p in Directory.GetFiles(Environment.GetFolderPath(dir), "*.lnk", SearchOption.AllDirectories))
                {
                    string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                    if (Array.IndexOf(new[] { "google chrome", "microsoft edge", "brave", "firefox", "excel", "word", "powerpoint", "telegram", "chatgpt", "visual studio code", "spotify", "discord", "zoom" }, n) >= 0)
                        if (n != "chatgpt")
                            Open(n.Replace("google chrome", "chrome").Replace("microsoft edge", "edge").Replace("powerpoint", "power point"), p);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        profile.Add("volume up", "Increase volume", () => Media(175));
        profile.Add("volume down", "Decrease volume", () => Media(174));
        profile.Add("toggle mute", "Mute or unmute", () => Media(173));
        profile.Add("play or pause", "Media playback", () => Media(179));
        profile.Add("next track", "Skip track", () => Media(176));
        profile.Add("show commands", "Restore window", Restore);
        profile.Add("stop listening", "Release microphone", Stop);
        profile.Add("ask assistant", "Ask local Qwen a question", () => Ask(true));
        profile.Read(lines, path => Process.Start(path));
    }

    Assistant activeChat;
    bool resumeCommands;
    readonly Conversation conversation = new Conversation();
    void Ask(bool voice)
    {
        resumeCommands = engine != null;
        Stop();
        Restore();
        try { using (activeChat = new Assistant(conversation,voice)) activeChat.ShowDialog(this); }
        finally { activeChat = null; if (resumeCommands) Start(); }
    }

    void Restore()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    void Filter()
    {
        list.Items.Clear();
        if (profile == null)
            return;
        foreach (string p in profile.Phrases())
            if (p.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                list.Items.Add(p);
    }

    void Reload()
    {
        var previous = profile;
        bool resume = engine != null;
        try
        {
            Directory.CreateDirectory(folder);
            if (!File.Exists(config))
                File.Copy(sample, config);
            Setup(File.ReadAllLines(config));
            if (resume)
                using (var check = Build())
                {
                }
        }
        catch (Exception ex)
        {
            profile = previous;
            last.Text = ex.Message;
            return;
        }

        if (resume)
            Stop();
        search.Clear();
        Filter();
        last.Text = list.Items.Count + " commands loaded";
        if (resume)
            Start();
    }

    SpeechRecognitionEngine Build()
    {
        var e = new SpeechRecognitionEngine();
        try
        {
            var g = new GrammarBuilder();
            g.Culture = e.RecognizerInfo.Culture;
            g.Append(new Choices(profile.Phrases()));
            e.LoadGrammar(new Grammar(g));
            return e;
        }
        catch
        {
            e.Dispose();
            throw;
        }
    }

    void Stop()
    {
        var e = engine;
        engine = null;
        orb.SetPhase(Phase.Quiet);
        if (e != null)
            e.Dispose();
        status.Text = "Microphone off";
        listen.Text = "Start listening";
    }

    void Start()
    {
        if (profile == null)
        {
            Reload();
            if (profile == null)
                return;
        }

        try
        {
            engine = Build();
            engine.AudioLevelUpdated += (s,a) => { if(s==engine) orb.Meter(a.AudioLevel); };
            engine.SetInputToDefaultAudioDevice();
            engine.SpeechRecognized += (s, a) => BeginInvoke((Action)delegate
            {
                if (s != engine)
                    return;
                if (a.Result.Confidence < profile.Threshold)
                {
                    last.Text = "Please repeat the whole command.";
                    return;
                }

                if (DateTime.UtcNow >= next)
                {
                    next = DateTime.UtcNow.AddSeconds(1.5);
                    Run(a.Result.Text);
                }
            });
            engine.RecognizeCompleted += (s, a) =>
            {
                if (!IsDisposed && s == engine)
                    BeginInvoke((Action)delegate
                    {
                        if (s == engine)
                        {
                            Stop();
                            last.Text = "Listening ended. Check your microphone and retry.";
                        }
                    });
            };
            engine.RecognizeAsync(RecognizeMode.Multiple);
            orb.SetPhase(Phase.Listening);
            status.Text = "Listening in English";
            listen.Text = "Stop listening";
            last.Text = "Try saying " + profile.Wake + " open calculator";
        }
        catch (Exception ex)
        {
            Stop();
            last.Text = "Could not start. Check your default microphone and desktop app permissions. " + ex.Message;
        }
    }

    void Run(string phrase)
    {
        if (profile == null)
            return;
        string name = profile.Match(phrase);
        if (name == null)
            return;
        last.Text = phrase;
        try
        {
            profile.Actions[name]();
        }
        catch (Exception ex)
        {
            last.Text = ex.Message;
        }
    }

    void Put(Control c, string t, int x, int y, int w, int h)
    {
        c.Text = t;
        c.SetBounds(x, y, w, h);
        Controls.Add(c);
    }

    Button Btn(string t, int x, int y, int w, Action a)
    {
        var b = new Button();
        Put(b, t, x, y, w, 40);
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = Color.Teal;
        b.ForeColor = Color.White;
        b.Click += delegate
        {
            a();
        };
        return b;
    }

    Voice()
    {
        Text = title;
        Font = new Font("Segoe UI", 11);
        BackColor = Color.White;
        ClientSize = new Size(510, 675);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        Put(orb, "", 0, 0, 118, 118);
        status.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        Put(status, "Starting", 122, 18, 220, 35);
        status.ForeColor = Color.White;
        last.ForeColor = Color.LightSteelBlue;
        status.BackColor = last.BackColor = VoiceOrb.Night;
        var header = new Panel { BackColor = VoiceOrb.Night };
        Put(header, "", 0, 0, 510, 118);
        header.SendToBack();
        listen = Btn("Start listening", 320, 16, 170, delegate
        {
            if (engine == null)
                Start();
            else
                Stop();
        });
        Put(last, "", 122, 62, 382, 55);
        last.BringToFront();
        listen.BringToFront();
        Put(search, "", 22, 136, 310, 30);
        search.TextChanged += delegate
        {
            Filter();
        };
        Btn("Ask AI", 345, 130, 142, () => Ask(false));
        Put(list, "", 22, 174, 466, 286);
        list.Sorted = true;
        list.SelectedIndexChanged += delegate
        {
            if (list.SelectedItem != null)
                last.Text = profile.Details[profile.Match(list.SelectedItem.ToString())];
        };
        list.DoubleClick += delegate
        {
            if (list.SelectedItem != null)
                Run(list.SelectedItem.ToString());
        };
        Btn("Microphone privacy", 22, 467, 222, delegate
        {
            Process.Start("ms-settings:privacy-microphone");
        });
        Btn("Sound settings", 259, 467, 229, delegate
        {
            Process.Start("ms-settings:sound");
        });
        Put(startup, "Start listening when I sign in to Windows", 22, 516, 470, 34);
        using (var k = Registry.CurrentUser.OpenSubKey(key))
            startup.Checked = k != null && k.GetValue("HelloPC") != null;
        startup.CheckedChanged += delegate
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(key))
                {
                    if (startup.Checked)
                        k.SetValue("HelloPC", "\"" + Application.ExecutablePath + "\"");
                    else
                        k.DeleteValue("HelloPC", false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        };
        Put(new Label(), "Select to preview. Double-click to run.", 22, 562, 470, 32);
        Btn("Edit commands", 22, 602, 150, delegate
        {
            Process.Start("notepad.exe", "\"" + config + "\"");
        });
        Btn("Reload", 182, 602, 120, Reload);
        Btn("Hide to tray", 312, 602, 176, delegate
        {
            Hide();
        });
        tray.Icon = SystemIcons.Application;
        tray.Text = "Hello PC - double-click to restore";
        tray.DoubleClick += delegate
        {
            Restore();
        };
        tray.ContextMenu = new ContextMenu();
        tray.ContextMenu.MenuItems.Add("Show", (s, e) => Restore());
        tray.ContextMenu.MenuItems.Add("Stop listening", (s, e) => {
            resumeCommands = false;
            if(activeChat != null) activeChat.Close();
            Stop();
        });
        tray.ContextMenu.MenuItems.Add("Exit", (s, e) => Close());
        Shown += delegate
        {
            tray.Visible = true;
            Reload();
            if (profile != null)
                Start();
            else
                status.Text = "Check settings";
        };
        FormClosing += delegate
        {
            tray.Dispose();
            Stop();
        };
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        try
        {
            using (var v = new Voice())
            {
                if (args.Length > 0 && args[0] == "--test")
                {
                    v.Setup(File.ReadAllLines(sample));
                    foreach (var p in v.profile.Phrases())
                        if (v.profile.Match(p) == null)
                            throw new Exception(p);
                    if (v.profile.Match("wrong PC open files") != null)
                        throw new Exception("Wake check");
                    var test = new Profile();
                    var log = new List<string>();
                    test.Read(new[] { "wake|hey computer", "confidence|0.8", "site|first|https://one.test", "site|second|https://two.test", "routine|both|second,first" }, log.Add);
                    test.Actions[test.Match("HEY COMPUTER both")]();
                    if (string.Join(",", log) != "https://two.test,https://one.test")
                        throw new Exception("Order");
                    foreach (string bad in new[]
                    {
                        "site|unsafe|file:///C:/a",
                        "site|bad|http://example.org",
                        "routine|bad|missing",
                        "confidence|0.1",
                        "site|same|https://one.test"
                    }

                    )
                    {
                        try
                        {
                            new Profile().Read(new[] { "wake|hey", "site|same|https://a.test", bad, "confidence|0.8" }, log.Add);
                            throw new Exception("Accepted " + bad);
                        }
                        catch (FormatException)
                        {
                        }
                    }

                    Console.WriteLine(v.profile.Actions.Count + " phrases; profile tests passed");
                    if (args.Length > 1 && args[1]=="ai")
                    {
                        using(var client=Conversation.Connect())
                        {
                            var chat=new Conversation();
                            Console.WriteLine(chat.Ask("What is two plus two?",client).GetAwaiter().GetResult());
                            Console.WriteLine(chat.Ask("Double that result.",client).GetAwaiter().GetResult());
                        }
                    }
                    if (args.Length > 1 && args[1]=="speech")
                        using (var e = v.Build())
                        {
                            foreach (var p in v.profile.Phrases())
                            {
                                var r = e.EmulateRecognize(p);
                                if (r == null || v.profile.Match(r.Text) == null)
                                    throw new Exception(p);
                            }

                            using(var d=Assistant.Dictation()) Console.WriteLine("Dictation loaded; speech simulation passed");
                        }

                    return 0;
                }

                Application.Run(v);
                return 0;
            }
        }
        catch (Exception ex)
        {
            if (args.Length > 0)
                Console.WriteLine(ex);
            else
                MessageBox.Show(ex.Message);
            return 1;
        }
    }
}



