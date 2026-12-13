/*
 * MainWindow.cs - Main game window
 *
 * Copyright (C) 2019-2025  Robert Schneckenhaus <robert.schneckenhaus@web.de>
 *
 * This file is part of freeserf.net. freeserf.net is based on freeserf.
 *
 * freeserf.net is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * freeserf.net is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with freeserf.net. If not, see <http://www.gnu.org/licenses/>.
 */

using Freeserf.Renderer;
using Silk.NET.Core;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Window;
using Silk.NET.Windowing;
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using static Freeserf.CommandLine;


namespace Freeserf
{
    class MainWindow : Silk.NET.Window.Window, IDisposable
    {
        enum MouseButtonIndex
        {
            Left = 0,
            Middle = 1,
            Right = 2
        }

        static MainWindow mainWindow = null;
        GameView gameView = null;
        readonly Network.INetworkDataReceiver networkDataReceiver;
        bool fullscreen = false;
        readonly bool[] pressedMouseButtons = new bool[3];
        readonly bool[] keysDown;
        int lastDragX = int.MinValue;
        int lastDragY = int.MinValue;
        static Global.InitInfo initInfo = null;
        static (int MonitorIndex, int X, int Y, int Width, int Height)? configuredWindowArea = null;
        static Data.DataSource dataSource = null;
        bool scrolled = false;
        // After a special click (left + right) the clicks of the released buttons are ignored.
        // Otherwise e.g. the map button would open the map after jumping to the castle.
        bool specialClickActive = false;
        Vector2D<int> clickPosition = Vector2D<int>.Zero;
        const long WheelResetMilliseconds = 500;
        float wheelDelta = 0.0f;
        long lastWheelTicks = 0;

        private MainWindow(WindowOptions options)
            : base(options)
        {
            var keyMaxValue = Enum.GetValues(typeof(Key)).Cast<int>().Max();
            keysDown = new bool[keyMaxValue + 1];
            networkDataReceiver = new Network.NetworkDataReceiverFactory().CreateReceiver();
            Load += MainWindow_Load;
        }

        private int Width
        {
            get => Size.X;
            set => Size = new Vector2D<int>(value, Size.Y);
        }
        private int Height
        {
            get => Size.Y;
            set => Size = new Vector2D<int>(Size.X, value);
        }


        public static MainWindow Create(string[] args)
        {
            if (mainWindow != null)
                throw new ExceptionFreeserf(ErrorSystemType.Application, "A main window can not be created twice.");

            string logDirectory = string.Empty;

            try
            {
#if !DEBUG
                logDirectory = FileSystem.Paths.IsWindows() ? Program.ExecutablePath : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "/freeserf";
                string logPath = Path.Combine(logDirectory, UserConfig.DefaultLogFile);
                Directory.CreateDirectory(logDirectory);
                Log.SetStream(new LogFileStream(logPath));
                Log.MaxSize = UserConfig.DefaultMaxLogSize;
#else
                Log.MaxSize = null; // Console output is not limited
#endif
                Log.SetLevel(UserConfig.DefaultLogLevel);
            }
            catch (IOException ex)
            {
                // Logging not possible. We can just write to a console here.
                Console.WriteLine("Error initializing logging: " + ex.Message);
            }

            try
            {
                bool configLoaded = UserConfig.Load(FileSystem.Paths.UserConfigPath);
                initInfo = Global.Init(args);

                Network.Network.DefaultClientFactory = new Network.ClientFactory();
                Network.Network.DefaultServerFactory = new Network.ServerFactory();

#if !DEBUG
                if (initInfo.ConsoleWindow || UserConfig.Logging.LogToConsole)
                {
                    Log.SetStream(Console.OpenStandardOutput());
                    Log.MaxSize = null; // Console output is not limited
                }
                else
                {
                    string logFile = string.IsNullOrWhiteSpace(UserConfig.Logging.LogFileName) ? UserConfig.DefaultLogFile : UserConfig.Logging.LogFileName;

                    if (!Path.IsPathRooted(logFile))
                        logFile = Path.Combine(logDirectory, logFile);

                    Log.SetStream(new LogFileStream(logFile));
                    Log.MaxSize = UserConfig.Logging.MaxLogSize;
                }

                if (!initInfo.LogLevelSet && UserConfig.Logging.LogLevel != Log.LogLevel)
                    Log.SetLevel(UserConfig.Logging.LogLevel);
#endif

                var data = Data.Data.GetInstance();
                string dataPath = Program.ExecutablePath;

                if (!data.Load(dataPath, UserConfig.Game.GraphicDataUsage, UserConfig.Game.SoundDataUsage, UserConfig.Game.MusicDataUsage))
                {
                    Log.Error.Write(ErrorSystemType.Data, "Error loading game data.");
                    return null;
                }

                dataSource = data.GetDataSource();

                var configuredSize = LimitResolution(UserConfig.Video.ResolutionWidth, UserConfig.Video.ResolutionHeight);
                UserConfig.Video.ResolutionWidth = configuredSize.X;
                UserConfig.Video.ResolutionHeight = configuredSize.Y;

                // A window area given by the command line is only used for this start.
                if (initInfo.ScreenSizeGiven || initInfo.WindowPositionGiven)
                {
                    configuredWindowArea = (UserConfig.Video.MonitorIndex, UserConfig.Video.WindowX, UserConfig.Video.WindowY,
                        UserConfig.Video.ResolutionWidth, UserConfig.Video.ResolutionHeight);
                }

                if (initInfo.MonitorIndex == -1)
                    initInfo.MonitorIndex = UserConfig.Video.MonitorIndex;
                if (initInfo.WindowX == -1)
                    initInfo.WindowX = UserConfig.Video.WindowX;
                if (initInfo.WindowY == -1)
                    initInfo.WindowY = UserConfig.Video.WindowY;
                if (initInfo.ScreenWidth == -1)
                    initInfo.ScreenWidth = UserConfig.Video.ResolutionWidth;
                if (initInfo.ScreenHeight == -1)
                    initInfo.ScreenHeight = UserConfig.Video.ResolutionHeight;
                if (initInfo.Fullscreen == null)
                    initInfo.Fullscreen = UserConfig.Video.Fullscreen;

                var screenSize = LimitResolution(initInfo.ScreenWidth, initInfo.ScreenHeight);
                initInfo.ScreenWidth = screenSize.X;
                initInfo.ScreenHeight = screenSize.Y;

                // On the first start (or if the saved window does not fit the monitor anymore)
                // the window size is based on the monitor size. On the first start the aspect
                // ratio of the monitor is used, otherwise the configured one is kept.
                var monitorBounds = GetMonitorBounds(initInfo.MonitorIndex);

                if (monitorBounds != null && !initInfo.ScreenSizeGiven &&
                    (!configLoaded || initInfo.ScreenWidth > monitorBounds.Value.Size.X || initInfo.ScreenHeight > monitorBounds.Value.Size.Y))
                {
                    var bounds = monitorBounds.Value;
                    float ratio = configLoaded
                        ? (float)initInfo.ScreenWidth / initInfo.ScreenHeight
                        : Math.Max(4.0f / 3.0f, (float)bounds.Size.X / bounds.Size.Y);
                    var size = GetDefaultWindowSize(bounds.Size, ratio);

                    initInfo.ScreenWidth = size.X;
                    initInfo.ScreenHeight = size.Y;

                    if (!initInfo.WindowPositionGiven)
                    {
                        // center it (the title bar is checked when the window was created)
                        initInfo.WindowX = bounds.Origin.X + (bounds.Size.X - size.X) / 2;
                        initInfo.WindowY = bounds.Origin.Y + (bounds.Size.Y - size.Y) / 2;
                    }
                }

                /*float ratio = (float)initInfo.ScreenWidth / (float)initInfo.ScreenHeight;
                bool reducedWidth = false;
                bool reducedHeight = false;

                var screen = Screen.FromHandle(Handle);

                if (initInfo.ScreenWidth > screen.Bounds.Width)
                {
                    initInfo.ScreenWidth = screen.Bounds.Width;
                    reducedWidth = true;
                }

                if (initInfo.ScreenHeight > screen.Bounds.Height)
                {
                    initInfo.ScreenHeight = screen.Bounds.Height;
                    reducedHeight = true;
                }

                if (reducedHeight)
                {
                    initInfo.ScreenWidth = Misc.Round(initInfo.ScreenHeight * ratio);

                    if (initInfo.ScreenWidth > screen.Bounds.Width)
                    {
                        initInfo.ScreenWidth = screen.Bounds.Width;
                        reducedWidth = true;
                    }
                }

                if (reducedWidth)
                {
                    initInfo.ScreenHeight = Misc.Round(initInfo.ScreenWidth / ratio);
                }*/

                UserConfig.Video.MonitorIndex = initInfo.MonitorIndex;
                UserConfig.Video.WindowX = initInfo.WindowX;
                UserConfig.Video.WindowY = initInfo.WindowY;
                UserConfig.Video.ResolutionWidth = initInfo.ScreenWidth;
                UserConfig.Video.ResolutionHeight = initInfo.ScreenHeight;
                UserConfig.Video.Fullscreen = initInfo.Fullscreen.Value;

                var options = new WindowOptions(
                    true,
                    new Vector2D<int>(initInfo.WindowX, initInfo.WindowY),
                    new Vector2D<int>(initInfo.ScreenWidth, initInfo.ScreenHeight),
                    50.0,
                    50.0,
                    GraphicsAPI.Default,
                    Global.VERSION,
                    WindowState.Normal,
                    WindowBorder.Resizable,
                    true,
                    false,
                    new VideoMode(),
                    24
                );
  
                return mainWindow = new MainWindow(options);
            }
            catch (Exception ex)
            {
                ReportException("Init", ex);
                return null;
            }
        }

        public static RawImage LoadEmbeddedRawImage(string resourceName)
        {
            var asm = Assembly.GetExecutingAssembly();
            resourceName = asm.GetManifestResourceNames().FirstOrDefault(r => r.Contains(resourceName));

            using var stream = asm.GetManifestResourceStream(resourceName)
                ?? throw new Exception($"Resource not found: {resourceName}");

            var image = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);

            return new RawImage(image.Width, image.Height, image.Data);
        }

        void SetWindowSizeLimits()
        {
            int width = initInfo.ScreenWidth;
            int height = initInfo.ScreenHeight;
            float ratio = (float)width / height;
            int divisor = (int)System.Numerics.BigInteger.GreatestCommonDivisor(width, height);

            SetSizeLimits(SizeWithRatio(ratio, MinScreenWidth, MinScreenHeight, true),
                SizeWithRatio(ratio, Global.MAX_VIRTUAL_SCREEN_WIDTH, Global.MAX_VIRTUAL_SCREEN_HEIGHT, false),
                width / divisor, height / divisor);
        }

        const int MinScreenWidth = 640;
        const int MinScreenHeight = 480;

        // Largest (or smallest) size with the aspect ratio that fits into (or covers) the given size.
        static Vector2D<int> SizeWithRatio(float ratio, int maxWidth, int maxHeight, bool atLeast)
        {
            bool byHeight = atLeast ? maxWidth / ratio <= maxHeight : maxWidth / ratio > maxHeight;
            return byHeight
                ? new Vector2D<int>((int)Math.Round(maxHeight * ratio), maxHeight)
                : new Vector2D<int>(maxWidth, (int)Math.Round(maxWidth / ratio));
        }

        // Brings the resolution into the allowed range. The aspect ratio is kept,
        // only an extreme ratio which does not fit into the range is changed.
        static Vector2D<int> LimitResolution(int width, int height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);
            float ratio = (float)width / height;
            var size = new Vector2D<int>(width, height);

            if (size.X < MinScreenWidth || size.Y < MinScreenHeight)
                size = SizeWithRatio(ratio, MinScreenWidth, MinScreenHeight, true);

            if (size.X > Global.MAX_VIRTUAL_SCREEN_WIDTH || size.Y > Global.MAX_VIRTUAL_SCREEN_HEIGHT)
                size = SizeWithRatio(ratio, Global.MAX_VIRTUAL_SCREEN_WIDTH, Global.MAX_VIRTUAL_SCREEN_HEIGHT, false);

            return new Vector2D<int>(Math.Clamp(size.X, MinScreenWidth, Global.MAX_VIRTUAL_SCREEN_WIDTH),
                Math.Clamp(size.Y, MinScreenHeight, Global.MAX_VIRTUAL_SCREEN_HEIGHT));
        }

        // 2/3 of the monitor is used, with the given aspect ratio.
        static Vector2D<int> GetDefaultWindowSize(Vector2D<int> monitorSize, float ratio)
        {
            var size = SizeWithRatio(ratio, monitorSize.X * 2 / 3, monitorSize.Y * 2 / 3, false);

            return LimitResolution(size.X, size.Y);
        }

        static Rectangle<int>? GetMonitorBounds(int index)
        {
            try
            {
                var platform = Silk.NET.Windowing.Window.GetWindowPlatform(false);
                var monitor = platform.GetMonitors().FirstOrDefault(m => m.Index == index) ?? platform.GetMainMonitor();

                return monitor?.Bounds;
            }
            catch
            {
                return null;
            }
        }

        private IMonitor GetMonitorByIndex(int index)
        {
            try
            {
                return Silk.NET.Windowing.Window.GetWindowPlatform(false).GetMonitors().FirstOrDefault(m => m.Index == index);
            }
            catch
            {
                return null;
            }
        }

        private void MainWindow_Load()
        {
            try
            {
                if (Monitor != null && UserConfig.Video.MonitorIndex != Monitor.Index)
                {
                    int configMonitorIndex = UserConfig.Video.MonitorIndex;
                    IMonitor monitor = GetMonitorByIndex(configMonitorIndex);

                    // Monitor not found, try default monitor or keep the one currently used.
                    if (monitor == null)
                    {
                        if (Monitor.Index == UserConfig.DefaultMonitorIndex)
                        {
                            monitor = Monitor;
                        }
                        else
                        {
                            monitor = GetMonitorByIndex(UserConfig.DefaultMonitorIndex) ?? Monitor;
                        }

                        UserConfig.Video.MonitorIndex = monitor.Index;
                    }

                    // Move it there
                    var origin = monitor.Bounds.Origin;

                    if (configMonitorIndex == monitor.Index)
                    {
                        Position = new Vector2D<int>(origin.X + UserConfig.Video.WindowX, origin.Y + UserConfig.Video.WindowY);
                    }
                    else
                    {
                        UserConfig.Video.WindowX = UserConfig.DefaultWindowX;
                        UserConfig.Video.WindowY = UserConfig.DefaultWindowY;

                        Position = new Vector2D<int>(origin.X + UserConfig.DefaultWindowX, origin.Y + UserConfig.DefaultWindowY);
                    }
                }

                State.Init(this);
                gameView = new(dataSource, new Size(initInfo.ScreenWidth, initInfo.ScreenHeight),
                    DeviceType.Desktop, SizingPolicy.FitRatio, OrientationPolicy.Fixed);
                gameView.FullscreenRequestHandler = FullscreenRequestHandler;
                gameView.Resize(Width, Height);

                CursorVisible = false; // hide cursor
                DoubleClickTime = 300;

                gameView.Closed += GameView_Closed;
                Closing += MainWindow_Closing;
                Render += MainWindow_Render;
                Update += MainWindow_Update;
                Resize += MainWindow_Resize;
                StateChanged += MainWindow_StateChanged;
                WindowAreaChanged += MainWindow_WindowAreaChanged;

                // The game is rendered with the initial size (virtual screen). When the user resizes
                // the window, it is scaled. The aspect ratio is kept so there are no black bars.
                // The new size is saved and used as the rendering size on the next start.
                SetWindowSizeLimits();

                // The position is the one of the client area. If the window or its title bar
                // is not visible on the monitor, the window is centered on it.
                if (initInfo.Fullscreen != true && !initInfo.WindowPositionGiven)
                    CenterOnMonitorIfNotVisible();

                MakeCurrent();

                var icon = LoadEmbeddedRawImage("icon.png");
                mainWindow.SetWindowIcon(ref icon);
                
                if (initInfo.Fullscreen == true)
                    SetFullscreen(true);
            }
            catch (Exception ex)
            {
                ReportException("Load", ex);
            }
        }

        private void MainWindow_WindowAreaChanged(IMonitor monitor, Vector2D<int> position, Vector2D<int> size, bool fullscreen)
        {
            if (monitor != null)
                UserConfig.Video.MonitorIndex = monitor.Index;

            UserConfig.Video.WindowX = position.X;
            UserConfig.Video.WindowY = position.Y;
            UserConfig.Video.ResolutionWidth = size.X;
            UserConfig.Video.ResolutionHeight = size.Y;
            UserConfig.Video.Fullscreen = fullscreen;
        }

        private static void Exit()
        {
            mainWindow?.Close();
        }

        private void GameView_Closed(object sender, EventArgs e)
        {
            if (gameView != null)
            {
                gameView = null;
                Exit();
            }
        }

        protected void MainWindow_Closing()
        {
            // TODO: Ask for saving?

            // TODO
            //if (debugConsole != null)
            //    debugConsole.Close();

            if (gameView != null)
            {
                var view = gameView;
                gameView = null;
                view.Close();
            }

            // Test instances must not overwrite the user config (window positions etc.).
            if (initInfo?.MultiplayerTest == true)
                return;

            if (configuredWindowArea != null)
            {
                var area = configuredWindowArea.Value;
                UserConfig.Video.MonitorIndex = area.MonitorIndex;
                UserConfig.Video.WindowX = area.X;
                UserConfig.Video.WindowY = area.Y;
                UserConfig.Video.ResolutionWidth = area.Width;
                UserConfig.Video.ResolutionHeight = area.Height;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FileSystem.Paths.UserConfigPath));
                UserConfig.Save(FileSystem.Paths.UserConfigPath);
            }
            catch
            {
                // ignore
            }
        }

        static void ReportException(string source, Exception exception)
        {
            Log.Error.Write(ErrorSystemType.Application, $"{source}: {exception.Message}{Environment.NewLine}{exception.StackTrace}");

            // The log may only be written to a console window which is closed now.
            try
            {
                string crashFile = Path.Combine(Path.GetDirectoryName(FileSystem.Paths.UserConfigPath), "crash.log");
                File.AppendAllText(crashFile, $"{DateTime.Now} {source}: {exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch
            {
                // ignore
            }

            mainWindow?.SetFullscreen(false, false);

            // TODO: how to implement crash handle window?
            //if (crashHandlerForm.RaiseException(exception) == UI.CrashReaction.Restart)
            //    Process.Start(Assembly.GetEntryAssembly().Location);

            Exit();
        }

        bool FullscreenRequestHandler(bool fullscreen)
        {
            if (this.fullscreen != fullscreen)
            {
                this.fullscreen = fullscreen;

                WindowState = fullscreen ? WindowState.Fullscreen : WindowState.Normal;
            }

            return true;
        }

        bool SetFullscreen(bool fullscreen, bool save = true)
        {
            if (this.fullscreen == fullscreen)
                return false;

            if (gameView == null)
                return false;

            gameView.Fullscreen = fullscreen;

            if (save)
                UserConfig.Video.Fullscreen = gameView.Fullscreen;

            return gameView.Fullscreen == fullscreen; // dit it work?
        }

        bool ToggleFullscreen()
        {
            return SetFullscreen(!fullscreen);
        }

        void ZoomIn()
        {
            if (gameView.Zoom < 4.0f)
                gameView.Zoom += 0.5f;
        }

        void ZoomOut()
        {
            if (gameView.Zoom > 0.0f)
                gameView.Zoom -= 0.5f;
        }

        private void MainWindow_Resize(Vector2D<int> size)
        {
            gameView.Resize(size.X, size.Y);
        }

        private void MainWindow_Render(double delta)
        {
            if (!Initialized)
                return;

            try
            {
                gameView?.Render();
            }
            catch (Exception ex)
            {
                ReportException("Render", ex);
                return;
            }

            SwapBuffers();
        }

        private void MainWindow_Update(double delta)
        {
            if (gameView != null)
            {
                gameView.NetworkDataReceiver = networkDataReceiver;
                gameView.UpdateNetworkEvents();
            }
        }

        private float? preMinimizedVolume = null;

        private void MainWindow_StateChanged(WindowState state)
        {
            // Mute audio while minimized
            if (state == WindowState.Minimized)
            {
                var volumeControl = gameView.AudioFactory.GetAudio()?.GetVolumeController();

                preMinimizedVolume = volumeControl?.Volume;
                volumeControl?.SetVolume(0.0f);
            }
            else if (preMinimizedVolume != null)
            {
                var volumeControl = gameView.AudioFactory.GetAudio()?.GetVolumeController();
                
                volumeControl?.SetVolume(preMinimizedVolume.Value);
                preMinimizedVolume = null;
            }
        }

        static Event.Button ConvertMouseButtons(MouseButtons buttons)
        {
            if (buttons.HasFlag(MouseButtons.Left))
                return Event.Button.Left;
            else if (buttons.HasFlag(MouseButtons.Right))
                return Event.Button.Right;
            else if (buttons.HasFlag(MouseButtons.Middle))
                return Event.Button.Middle;
            else
                return Event.Button.None;
        }

        protected override void OnKeyUp(Key key, KeyModifiers modifiers)
        {
            keysDown[(int)key] = false;

            base.OnKeyUp(key, modifiers);
        }

        protected override void OnKeyDown(Key key, KeyModifiers modifiers)
        {
            try
            {
                keysDown[(int)key] = true;

                if (modifiers.HasFlag(KeyModifiers.Control) && key == Key.F)
                {
                    ToggleFullscreen();
                    return;
                }

                switch (key)
                {
                    case Key.Left:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.Left, 0);
                        break;
                    case Key.Right:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.Right, 0);
                        break;
                    case Key.Up:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.Up, 0);
                        break;
                    case Key.Down:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.Down, 0);
                        break;
                    case Key.PageUp:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.PageUp, (byte)modifiers);
                        break;
                    case Key.PageDown:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.PageDown, (byte)modifiers);
                        break;
                    case Key.Escape:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.Escape, 0);
                        break;
                    case Key.F5:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.F5, 0);
                        break;
                    case Key.F6:
                        gameView?.NotifySystemKeyPressed(Event.SystemKey.F6, 0);
                        break;
                    case Key.F11:
                        ToggleFullscreen();
                        break;
                    case Key.Enter:
                        gameView?.NotifyKeyPressed(Event.SystemKeys.Return, (byte)modifiers);
                        break;
                    case Key.Backspace:
                        gameView?.NotifyKeyPressed(Event.SystemKeys.Backspace, (byte)modifiers);
                        break;
                    case Key.Delete:
                        gameView?.NotifyKeyPressed(Event.SystemKeys.Delete, (byte)modifiers);
                        break;
                    case Key.Tab:
                        gameView?.NotifyKeyPressed(Event.SystemKeys.Tab, (byte)modifiers);
                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                ReportException("KeyDown", ex);
            }

            base.OnKeyDown(key, modifiers);
        }

        protected override void OnKeyChar(char character, KeyModifiers modifiers)
        {
            try
            {
                if (character >= 32 && character < 128)
                    gameView?.NotifyKeyPressed(character, (byte)modifiers);

                switch (character)
                {
                    case '<':
                        if (gameView.CanZoom)
                            ZoomOut();
                        else
                            gameView?.NotifyKeyPressed(character, (byte)modifiers);
                        break;
                    case '>':
                        if (gameView.CanZoom)
                            ZoomIn();
                        else
                            gameView?.NotifyKeyPressed(character, (byte)modifiers);
                        break;
                    case 'ä':
                    case 'Ä':
                    case 'ö':
                    case 'Ö':
                    case 'ü':
                    case 'Ü':
                        gameView?.NotifyKeyPressed(character, (byte)modifiers);
                        break;
                }
            }
            catch (Exception ex)
            {
                ReportException("KeyPress", ex);
            }

            base.OnKeyChar(character, modifiers);
        }

        protected override void OnMouseMoveDelta(Vector2D<int> position, MouseButtons buttons, Vector2D<int> delta)
        {
            if (gameView == null)
                return;

            try
            {
                if (delta.X == 0 && delta.Y == 0)
                    return;

                UpdateMouseState(buttons);

                if (buttons.HasFlag(MouseButtons.Right))
                {
                    if (lastDragX == int.MinValue)
                        return;

                    bool dragAllowed = gameView.NotifyDrag(position.X, position.Y, lastDragX - position.X, lastDragY - position.Y, ConvertMouseButtons(buttons));

                    // lock the mouse if dragging with right button
                    if (dragAllowed)
                    {
                        scrolled = true;
                    }
                    else if (buttons.HasFlag(MouseButtons.Left))
                    {
                        gameView.SetCursorPosition(position.X, position.Y);
                    }

                    lastDragX = position.X;
                    lastDragY = position.Y;
                }
                else
                {
                    lastDragX = int.MinValue;
                    lastDragY = int.MinValue;
                    gameView.SetCursorPosition(position.X, position.Y);
                }
            }
            catch (Exception ex)
            {
                ReportException("MouseMove", ex);
            }

            base.OnMouseMoveDelta(position, buttons, delta);
        }

        protected override void OnMouseUp(Vector2D<int> position, MouseButtons button)
        {
            UpdateMouseState(button, false);

            // restore cursor from successful locked dragging
            if (button.HasFlag(MouseButtons.Right))
            {
                lastDragX = int.MinValue;
                lastDragY = int.MinValue;
                CursorMode = CursorVisible ? CursorMode.Normal : CursorMode.Hidden;
                if (scrolled && UserConfig.Game.Options.HasFlag(Option.ResetCursorAfterScrolling))
                {
                    CursorPosition = new Vector2(Width / 2, Height / 2);
                    gameView.SetCursorPosition(Width / 2, Height / 2);
                }
                scrolled = false;                
                gameView.NotifyStopDrag();                
            }

            base.OnMouseUp(position, button);
        }

        protected override void OnMouseDown(Vector2D<int> position, MouseButtons button)
        {
            UpdateMouseState(button, true);

            // A new click starts.
            if (!pressedMouseButtons[(int)MouseButtonIndex.Left] || !pressedMouseButtons[(int)MouseButtonIndex.Right])
                specialClickActive = false;

            clickPosition = position;

            // left + right = special click
            // Shift + left is a special click as well, e.g. for devices
            // which can't press both buttons at once (Magic Mouse, trackpad).
            if (button.HasFlag(MouseButtons.Left) || button.HasFlag(MouseButtons.Right))
            {
                try
                {
                    bool shiftClick = button == MouseButtons.Left && CurrentKeyModifiers.HasFlag(KeyModifiers.Shift);

                    if (shiftClick ||
                        (pressedMouseButtons[(int)MouseButtonIndex.Left] &&
                        pressedMouseButtons[(int)MouseButtonIndex.Right]))
                    {
                        specialClickActive = true;
                        gameView?.NotifySpecialClick(position.X, position.Y);
                    }
                    else
                    {
                        lastDragX = position.X;
                        lastDragY = position.Y;

                        if (button.HasFlag(MouseButtons.Right))
                            CursorMode = CursorMode.Disabled;

                        gameView?.NotifyClick(position.X, position.Y, ConvertMouseButtons(button), false);
                    }
                }
                catch (Exception ex)
                {
                    ReportException("MouseDown", ex);
                }
            }

            base.OnMouseDown(position, button);
        }

        protected override void OnClick(Vector2D<int> position, MouseButtons button)
        {
            // left + right = special click
            if (button.HasFlag(MouseButtons.Left) || button.HasFlag(MouseButtons.Right))
            {
                if (
                    pressedMouseButtons[(int)MouseButtonIndex.Left] &&
                    pressedMouseButtons[(int)MouseButtonIndex.Right]
                )
                return; // special clicks are handled in OnMouseDown

                if (specialClickActive)
                {
                    // The click of a button released after a special click.
                    if (!pressedMouseButtons[(int)MouseButtonIndex.Left] && !pressedMouseButtons[(int)MouseButtonIndex.Right])
                        specialClickActive = false;

                    return;
                }
            }

            try
            {
                gameView?.NotifyClick(clickPosition.X, clickPosition.Y, ConvertMouseButtons(button), true);
            }
            catch (Exception ex)
            {
                ReportException("MouseClick", ex);
            }

            base.OnClick(position, button);
        }

        protected override void OnDoubleClick(Vector2D<int> position, MouseButtons button)
        {
            try
            {
                if (button == MouseButtons.Left || button == MouseButtons.Right)
                    gameView?.NotifyDoubleClick(position.X, position.Y, ConvertMouseButtons(button));
            }
            catch (Exception ex)
            {
                ReportException("MouseDoubleClick", ex);
            }

            base.OnDoubleClick(position, button);
        }

        protected override void OnMouseWheel(Vector2D<int> position, float delta)
        {
            try
            {
                // Devices like the Magic Mouse or trackpads send many small deltas.
                // They are summed up and a step is only performed for each full unit.
                // A remainder is dropped after a short pause or a change of direction.
                long now = Environment.TickCount64;

                if (now - lastWheelTicks > WheelResetMilliseconds || Math.Sign(delta) != Math.Sign(wheelDelta))
                    wheelDelta = 0.0f;

                lastWheelTicks = now;
                wheelDelta += delta * UserConfig.Input.WheelSensitivity;

                int steps = (int)wheelDelta;
                wheelDelta -= steps;
                int direction = Math.Sign(steps);

                // Lists under the cursor are scrolled, otherwise the map is zoomed.
                for (int i = 0; i < Math.Abs(steps); ++i)
                {
                    if (gameView?.NotifyWheel(position.X, position.Y, direction) == true)
                    {
                        // handled by the gui
                    }
                    else if (direction < 0)
                        ZoomOut();
                    else
                        ZoomIn();
                }
            }
            catch (Exception ex)
            {
                ReportException("MouseWheel", ex);
            }

            base.OnMouseWheel(position, delta);
        }

        void UpdateMouseState(MouseButtons buttons, bool? pressed = null)
        {
            if (pressed.HasValue)
            {
                if (buttons.HasFlag(MouseButtons.Left))
                    pressedMouseButtons[(int)MouseButtonIndex.Left] = pressed.Value;
                if (buttons.HasFlag(MouseButtons.Right))
                    pressedMouseButtons[(int)MouseButtonIndex.Right] = pressed.Value;
                if (buttons.HasFlag(MouseButtons.Middle))
                    pressedMouseButtons[(int)MouseButtonIndex.Middle] = pressed.Value;
            }
            else
            {
                pressedMouseButtons[(int)MouseButtonIndex.Left] = buttons.HasFlag(MouseButtons.Left);
                pressedMouseButtons[(int)MouseButtonIndex.Right] = buttons.HasFlag(MouseButtons.Right);
                pressedMouseButtons[(int)MouseButtonIndex.Middle] = buttons.HasFlag(MouseButtons.Middle);
            }
        }

        protected override void OnMouseEnter()
        {
            //Cursor = MouseCursor.Empty;
            // CursorVisible = false;
        }

        protected override void OnMouseLeave()
        {
            //Cursor = MouseCursor.Default;
            // CursorVisible = true;
        }


#region IDisposable

        private bool disposed = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposed)
            {
                if (disposing)
                {
                    gameView?.Dispose();

                    // TODO: dispose managed resources
                }

                // TODO: dispose unmanaged resources

                disposed = true;
            }
        }

        void IDisposable.Dispose()
        {
            Dispose(true);
        }

#endregion

    }
}
