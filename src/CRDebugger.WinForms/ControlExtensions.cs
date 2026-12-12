using System.Windows.Forms;

namespace CRDebugger.WinForms;

/// <summary>WinForms コントロール用の拡張メソッド</summary>
internal static class ControlExtensions
{
    /// <summary>
    /// 直下の子コントロールの Z オーダーを反転し、追加した順にドッキングが適用されるようにする。
    /// WinForms は Z オーダーの背面（最後に追加したもの）から順にドッキングするため、
    /// 先に追加した Top / Left を優先し、Fill を最後に配置したい場合は追加後に1回だけ呼ぶ。
    /// </summary>
    public static void ApplyDockInAddOrder(this Control parent)
    {
        foreach (var child in parent.Controls.Cast<Control>().ToArray())
            child.BringToFront();
    }

    /// <summary>
    /// UIスレッドで安全にアクションを実行する。
    /// InvokeRequired の場合は Invoke でマーシャリングし、
    /// ハンドル未作成・破棄済み・破棄競合時は何もしない。
    /// </summary>
    public static void SafeInvoke(this Control control, Action action)
    {
        if (control.IsDisposed || !control.IsHandleCreated) return;
        if (control.InvokeRequired)
        {
            try { control.Invoke(action); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }
        else
        {
            action();
        }
    }
}
