using System;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// S0.5（ADR-001）：命令层的 MonoBehaviour 侧。与 `KitchenGame` 分文件同名 partial，
    /// 所以能直接读写 `started` / `menuOpen` / `tablet` / `confirmRestart` 这些既有字段，
    /// 而挂在 prefab 上的 uGUI 组件只需要调这里的 public 方法（`I-47`）。
    ///
    /// 三件由本文件从 IMGUI 接过来的事：
    ///   1. `DispatchUiCommand` —— 五个命令的唯一入口；
    ///   2. `RefreshCursor` —— 取代原来散在 8 处的 `SetCursor(...)` 调用（`I-37`）；
    ///      原来的私有 `SetCursor(bool)` 保留为纯写入原语，不再被业务代码直接调。
    ///   3. `Quit()` 的实现体（`I-45`）—— 原来是 `KitchenHud.cs` 里的私有方法，
    ///      删 IMGUI 时会连带删掉 `Application.Quit()`，所以先搬到这里。
    /// </summary>
    public partial class KitchenGame
    {
        /// <summary>最近一次被受理的命令，供取证与调试查看；拒收的命令不会写进来。</summary>
        public M3UiCommand LastUiCommand { get; private set; }

        /// <summary>已受理命令的累计次数，用于断言「同一状态跃迁只发生一次」。</summary>
        public int UiCommandsAccepted { get; private set; }

        UiCommandState CommandState
        {
            get
            {
                return new UiCommandState
                {
                    started = started,
                    menuOpen = menuOpen,
                    tabletOpen = tablet != null && tablet.IsOpen,
                    confirmRestart = confirmRestart,
                    automated = automated,
                };
            }
        }

        /// <summary>当前这条命令是否会被受理。UI 层用它在按钮置灰前先自查，不必先发一次。</summary>
        public bool CanDispatch(M3UiCommand command)
        {
            // 正式门优先于 automated / 旧 smoke 旁路；Awake 未跑时 !world 也会命中。
            if (FormalGateBlocks(command)) return false;
            // D2：正式模式下“开始营业”与选猫页确认是同一个门，必须经 ConfirmPlayer。
            // 旧模式的真值表保持原样。
            if ((formalWorld || OpeningUiEnabled) && command == M3UiCommand.StartShift)
                return UiCommandRules.Accepts(command, CommandState) && CanConfirmPlayer(SelectedPlayerId);
            return UiCommandRules.Accepts(command, CommandState);
        }

        /// <summary>S4：进入现有重开确认展示态；营业始终由 menuOpen 暂停，不执行重开。</summary>
        public bool RequestRestartConfirmation()
        {
            if (FormalGateBlocks(M3UiCommand.ConfirmRestart)) return false;
            if (!started || !menuOpen || confirmRestart) return false;
            confirmRestart = true;
            return true;
        }

        /// <summary>S4：取消确认并返回暂停菜单，保留本轮模型、设置与购物车。</summary>
        public bool CancelRestartConfirmation()
        {
            if (!started || !menuOpen || !confirmRestart) return false;
            confirmRestart = false;
            return true;
        }

        internal void HandlePauseEscape()
        {
            if(confirmRestart)CancelRestartConfirmation();
            else if(started)menuOpen=!menuOpen;
            playerStartInputGate=blockHeldKey=true;
            RefreshCursor();pauseView?.Refresh();
        }

        /// <summary>
        /// 唯一的界面命令入口。返回 false 表示这条命令在当前状态下不适用，
        /// 此时**没有任何副作用**（不改状态、不动光标、不重画）。
        ///
        /// 边界：只处理上面五个命令。设置页六个控件按 `I-44` 裁定直调 setter，不经过这里；
        /// 平板桌面选软件、软件内返回桌面是纯 `TabletState` 迁移，也不经过这里。
        /// </summary>
        public bool DispatchUiCommand(M3UiCommand command)
        {
            if (!CanDispatch(command)) return false;
            switch (command)
            {
                case M3UiCommand.StartShift:
                    // D2：正式模式的开始营业走选猫确认的唯一入口；失败时无任何副作用。
                    // 旧开场仍只置 started，便于既有烟测与回归保持原语义。
                    if (formalWorld || OpeningUiEnabled)
                    {
                        if (!ConfirmPlayer(SelectedPlayerId)) return false;
                    }
                    else started = true;
                    break;
                case M3UiCommand.ResumeShift:
                    menuOpen = false;
                    playerStartInputGate=blockHeldKey=true;
                    break;
                case M3UiCommand.CloseTablet:
                    tablet.Close();
                    break;
                case M3UiCommand.ConfirmRestart:
                    // 正式确认重开与直接 Restart 共用 Replay；旧模式保留原 Restart 语义。
                    if (formalWorld || OpeningUiEnabled)
                    {
                        if (!Replay()) return false;
                    }
                    else RestartLegacy();
                    LastUiCommand = command;
                    UiCommandsAccepted++;
                    return true;
                case M3UiCommand.Quit:
                    Quit();
                    LastUiCommand = command;
                    UiCommandsAccepted++;
                    return true;
                default:
                    return false;
            }
            RefreshCursor();
            RefreshVisuals(true);
            LastUiCommand = command;
            UiCommandsAccepted++;
            return true;
        }

        /// <summary>
        /// 整局唯一的光标写法。原来分散在 8 处的 `SetCursor(...)` 全部收敛到这里
        /// （`KitchenGame.cs:84/97/100/103/249/280` 与 `KitchenHud.cs:107/122`），
        /// 判据见 `UiCommandRules.CursorShouldLock`。
        ///
        /// 调用时机：状态跃迁之后、以及每帧末尾（因为「按住右键」是逐帧输入）。
        /// 它本身是幂等的 —— 重复调用不会产生可见变化。
        ///
        /// <paramref name="focusOverride"/> 给 `OnApplicationFocus` 用：那个回调拿到的
        /// 实参比 `Application.isFocused` 更早可靠，不能在回调里回头读属性。
        /// </summary>
        public void RefreshCursor(bool? focusOverride = null)
        {
            UiCursorState s = new UiCursorState
            {
                started = started,
                menuOpen = menuOpen,
                tabletOpen = tablet.IsOpen,
                m3ModalOpen = M3ModalOpen,
                coldStorageOpen = ColdStorageOpen,
                openingModalOpen = FirstDayModalOpen,
                cookbookOpen = CookbookOpen,
                focused = focusOverride.HasValue ? focusOverride.Value : Application.isFocused,
                automated = automated,
                rightButtonHeld = Input.GetMouseButton(1),
            };
            SetCursor(CursorShouldLockForCurrentPage(s));
            // Modal commands refresh the cursor on their accepted state change.
            // Freeze/resume positional audio in that same frame, using the same
            // composed pause facts as the business clocks.
            if (AudioManager != null)
            {
                PauseInputs audioInputs = Inputs;
                audioInputs.focused = s.focused;
                AudioManager.SetScenePaused(PauseGate.IsPaused(audioInputs));
            }
        }

        /// <summary>供取证用：给定输入快照算出的光标期望值，不触碰真实 `Cursor`。</summary>
        public static bool CursorShouldLockFor(UiCursorState state) { return UiCommandRules.CursorShouldLock(state); }
        bool CursorShouldLockForCurrentPage(UiCursorState state)=>(CurrentDayPhase!=DayPhase.Closing||ClosingExploring)&&UiCommandRules.CursorShouldLock(state);

        /// <summary>
        /// `I-45`：退出游戏的唯一实现。原先是 `KitchenHud.cs` 里的私有方法，
        /// 删 IMGUI 会把它和 `Application.Quit()` 一起删掉，所以先搬到命令层。
        /// 编辑器里退播放模式（否则 `Application.Quit()` 在编辑器下无效），独立播放器里真退出。
        /// </summary>
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
