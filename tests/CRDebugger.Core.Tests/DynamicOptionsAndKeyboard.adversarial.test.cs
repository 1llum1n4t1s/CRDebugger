using CRDebugger.Core.Input;
using CRDebugger.Core.Options;

namespace CRDebugger.Core.Tests;

/// <summary>
/// DynamicOptionContainer と KeyboardShortcutManager の嫌がらせテスト
/// </summary>
public sealed class DynamicOptionsAndKeyboardAdversarialTests
{
    // ───────────────────────────────────
    // 🗡️ 境界値・極端入力 (Boundary Assault)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category boundary @severity high
    /// @description CRKey.None でショートカットを登録・発火できること
    /// @expected HandleKeyDown(CRKey.None, None) で発火する
    /// </summary>
    [Fact]
    public void Register_KeyNone_CanStillFire()
    {
        var mgr = new KeyboardShortcutManager();
        var fired = false;
        mgr.Register(new KeyCombination(CRKey.None, CRModifierKeys.None), () => fired = true);

        var handled = mgr.HandleKeyDown(CRKey.None, CRModifierKeys.None);

        Assert.True(handled);
        Assert.True(fired);
    }

    // ───────────────────────────────────
    // ⚡ 並行性 (Concurrency Havoc)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category concurrency @severity high
    /// @description 複数スレッドから同時にショートカットを登録しても例外が飛ばないこと
    /// @expected 全登録が完了（辞書破損で例外が出ないこと）
    /// </summary>
    [Fact]
    public void Register_ConcurrentRegistration_NoException()
    {
        var mgr = new KeyboardShortcutManager();
        var keys = Enum.GetValues<CRKey>();

        var exceptions = new List<Exception>();
        var threads = new Thread[10];
        for (var i = 0; i < threads.Length; i++)
        {
            var idx = i;
            threads[i] = new Thread(() =>
            {
                try
                {
                    for (var k = 0; k < 100; k++)
                    {
                        var key = keys[(idx * 100 + k) % keys.Length];
                        mgr.Register(new KeyCombination(key, CRModifierKeys.None), () => { });
                    }
                }
                catch (Exception ex)
                {
                    lock (exceptions) exceptions.Add(ex);
                }
            });
        }

        foreach (var t in threads) t.Start();
        foreach (var t in threads) t.Join();

        // KeyboardShortcutManager は ConcurrentDictionary を使うため、
        // 並行登録で例外が出ることは無い。収集した例外を実際に検査する。
        Assert.Empty(exceptions);

        // 登録された組み合わせが実際に引けることを確認する（辞書が壊れていないことの実証）。
        // 各スレッドは keys 配列を順に舐めるため、None を除く全キーが登録済みになる。
        var registered = mgr.GetAll();
        foreach (var key in keys)
        {
            if (key == CRKey.None) continue;
            Assert.Contains(registered.Keys, c => c.Key == key && c.Modifiers == CRModifierKeys.None);
        }
    }

    /// <summary>
    /// @adversarial @category concurrency @severity high
    /// @description 複数スレッドから同時にHandleKeyDownしても致命的エラーにならないこと
    /// @expected プロセス生存
    /// </summary>
    [Fact]
    public async Task HandleKeyDown_ConcurrentCalls_NoFatalError()
    {
        var mgr = new KeyboardShortcutManager();
        var counter = 0;
        mgr.Register(new KeyCombination(CRKey.F5, CRModifierKeys.None), () => Interlocked.Increment(ref counter));

        var tasks = Enumerable.Range(0, 50).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 100; i++)
                mgr.HandleKeyDown(CRKey.F5, CRModifierKeys.None);
        })).ToArray();

        await Task.WhenAll(tasks);
        Assert.True(counter > 0, "少なくとも1回は発火しているはず");
    }

    // ───────────────────────────────────
    // 🔀 状態遷移 (State Transition Attacks)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category state @severity high
    /// @description 同じキーを再登録するとアクションが上書きされること
    /// @expected 2回目のアクションのみ実行される
    /// </summary>
    [Fact]
    public void Register_SameKeyCombination_OverwritesAction()
    {
        var mgr = new KeyboardShortcutManager();
        var firstFired = false;
        var secondFired = false;
        var combo = new KeyCombination(CRKey.S, CRModifierKeys.Ctrl);

        mgr.Register(combo, () => firstFired = true);
        mgr.Register(combo, () => secondFired = true);
        mgr.HandleKeyDown(CRKey.S, CRModifierKeys.Ctrl);

        Assert.False(firstFired);
        Assert.True(secondFired);
    }

    /// <summary>
    /// @adversarial @category state @severity high
    /// @description Unregister 後に HandleKeyDown しても発火しないこと
    /// @expected false を返す
    /// </summary>
    [Fact]
    public void Unregister_ThenHandleKeyDown_ReturnsFalse()
    {
        var mgr = new KeyboardShortcutManager();
        var combo = new KeyCombination(CRKey.Z, CRModifierKeys.CtrlShift);
        mgr.Register(combo, () => { });
        mgr.Unregister(combo);

        var result = mgr.HandleKeyDown(CRKey.Z, CRModifierKeys.CtrlShift);

        Assert.False(result);
        Assert.Empty(mgr.GetAll());
    }

    /// <summary>
    /// @adversarial @category state @severity medium
    /// @description Enabled を切り替えながらキー処理しても一貫した結果になること
    /// @expected Enabled=true の時だけ発火
    /// </summary>
    [Fact]
    public void EnabledToggle_DuringHandling_ConsistentBehavior()
    {
        var mgr = new KeyboardShortcutManager();
        var count = 0;
        mgr.Register(new KeyCombination(CRKey.A, CRModifierKeys.None), () => count++);

        mgr.Enabled = true;
        mgr.HandleKeyDown(CRKey.A, CRModifierKeys.None);
        Assert.Equal(1, count);

        mgr.Enabled = false;
        Assert.False(mgr.HandleKeyDown(CRKey.A, CRModifierKeys.None));
        Assert.Equal(1, count); // 増えない

        mgr.Enabled = true;
        mgr.HandleKeyDown(CRKey.A, CRModifierKeys.None);
        Assert.Equal(2, count);
    }

    // ───────────────────────────────────
    // 🎭 型パンチ (Type Punching)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category type @severity high
    /// @description 同じ名前のオプションを複数登録してもクラッシュしないこと（Accepted仕様）
    /// @expected 両方とも Options に格納される（append動作）
    /// </summary>
    [Fact]
    public void DuplicateName_Registration_AppendsBoth()
    {
        var container = new DynamicOptionContainer("Dup");
        var a = false;
        var b = 0;

        container
            .AddBool("SameName", () => a, v => a = v)
            .AddInt("SameName", () => b, v => b = v);

        Assert.Equal(2, container.Options.Count);
        Assert.Equal("Dynamic.Dup.SameName", container.Options[0].Id);
        Assert.Equal("Dynamic.Dup.SameName", container.Options[1].Id);

        // 空文字名も登録でき、Id はカテゴリまでの形式になる
        container.AddBool("", () => a, v => a = v);
        Assert.Equal(3, container.Options.Count);
        Assert.Equal("Dynamic.Dup.", container.Options[2].Id);
    }

    /// <summary>
    /// @adversarial @category type @severity high
    /// @description AddAsyncAction の同期 Execute は fire-and-forget でありTask例外を伝搬しないこと
    /// @expected Execute() 呼び出しが例外を投げない
    /// </summary>
    [Fact]
    public void AddAsyncAction_SyncExecute_FireAndForget_NoException()
    {
        var container = new DynamicOptionContainer("Async");
        container.AddAsyncAction("Boom", async () =>
        {
            await Task.Delay(10);
            throw new InvalidOperationException("非同期爆発");
        });

        var action = container.Actions[0];
        // Execute は fire-and-forget なので例外は伝搬しない
        var ex = Record.Exception(() => action.Execute());
        Assert.Null(ex);
    }

    /// <summary>
    /// @adversarial @category type @severity medium
    /// @description AddBool の Setter に null を渡すと false にフォールバックすること
    /// @expected setter に false が渡される
    /// </summary>
    [Fact]
    public void AddBool_SetterCalledWithNull_FallsBackToFalse()
    {
        var container = new DynamicOptionContainer();
        var captured = true;
        container.AddBool("NullBool", () => captured, v => captured = v);

        container.Options[0].Setter!(null);

        Assert.False(captured);
    }

    // ───────────────────────────────────
    // 🌪️ カオス (Chaos Engineering)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category chaos @severity critical
    /// @description ショートカットのアクションが例外を投げた場合、HandleKeyDownが例外を伝搬すること
    /// @expected InvalidOperationException が飛ぶ
    /// </summary>
    [Fact]
    public void HandleKeyDown_ActionThrows_PropagatesException()
    {
        var mgr = new KeyboardShortcutManager();
        mgr.Register(new KeyCombination(CRKey.F5, CRModifierKeys.Ctrl),
            () => throw new InvalidOperationException("爆発"));

        Assert.Throws<InvalidOperationException>(() =>
            mgr.HandleKeyDown(CRKey.F5, CRModifierKeys.Ctrl));
    }

    /// <summary>
    /// @adversarial @category chaos @severity high
    /// @description Register に null アクションを渡すと ArgumentNullException がスローされること
    /// @expected ArgumentNullException
    /// </summary>
    [Fact]
    public void Register_NullAction_ThrowsArgumentNull()
    {
        var mgr = new KeyboardShortcutManager();

        Assert.Throws<ArgumentNullException>(() =>
            mgr.Register(new KeyCombination(CRKey.A, CRModifierKeys.None), null!));
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description GetAll が返すディクショナリを変更しても内部状態に影響しないこと
    /// @expected 元の登録数が変わらない
    /// </summary>
    [Fact]
    public void GetAll_ReturnedDictionary_IsDefensiveCopy()
    {
        var mgr = new KeyboardShortcutManager();
        var combo = new KeyCombination(CRKey.C, CRModifierKeys.Ctrl);
        mgr.Register(combo, () => { });

        var snapshot = mgr.GetAll() as Dictionary<KeyCombination, Action>;
        snapshot?.Clear();

        // 内部状態は影響を受けない
        Assert.Single(mgr.GetAll());
    }

}
