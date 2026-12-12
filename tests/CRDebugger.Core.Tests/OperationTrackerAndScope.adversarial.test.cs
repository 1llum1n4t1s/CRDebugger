using CRDebugger.Core.Profiler;

namespace CRDebugger.Core.Tests;

/// <summary>
/// OperationTracker, ProfilingScope, OperationMetrics の嫌がらせテスト
/// </summary>
public sealed class OperationTrackerAndScopeAdversarialTests
{
    // ───────────────────────────────────
    // 1. 境界値・極端入力 (Boundary Assault)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category boundary @severity critical
    /// @description Int64.MaxValueのIO値を記録してもオーバーフローしないこと
    /// @expected RecordNetworkIOがクラッシュせず、カウンターに値が加算される
    /// </summary>
    [Fact]
    public void RecordNetworkIO_Int64MaxValue_DoesNotOverflow()
    {
        var tracker = new OperationTracker();

        // long.MaxValue を記録しても互換用スナップショット更新・読み出しで例外が出ないこと
        // （Interlocked.Add / 集計が checked 演算になっていれば OverflowException で落ちる）。
        tracker.RecordNetworkIO(long.MaxValue, long.MaxValue);
        var thrown = Record.Exception(() =>
        {
            tracker.UpdateCounterSnapshot();
            tracker.GetNetworkCounters();
        });
        Assert.Null(thrown);

        // OS 実測値を混ぜず、明示記録した値だけがそのまま返る。
        Assert.Equal(long.MaxValue, tracker.GetNetworkCounters().Read);

        tracker.RecordStorageIO(0, long.MaxValue);
        tracker.UpdateCounterSnapshot();
        Assert.Equal(long.MaxValue, tracker.GetStorageCounters().Write);

        // さらに 1 を足すとラップアラウンドして long.MinValue になる（checked ではない）。
        // 将来 saturating 加算に変えるなら、このテストが落ちて仕様変更に気づける。
        tracker.RecordStorageIO(0, 1);
        tracker.UpdateCounterSnapshot();
        Assert.Equal(long.MinValue, tracker.GetStorageCounters().Write);
    }

    /// <summary>
    /// @adversarial @category boundary @severity medium
    /// @description メトリクスが0件の状態でGetAllMetrics/GetHotspotsが空リストを返すこと
    /// @expected 空のリストが返され、NullReferenceExceptionが起きないこと
    /// </summary>
    [Fact]
    public void GetAllMetrics_NoEntries_ReturnsEmptyList()
    {
        var tracker = new OperationTracker();

        Assert.Empty(tracker.GetAllMetrics());
        Assert.Empty(tracker.GetDurationHotspots());
        Assert.Empty(tracker.GetCpuHotspots());
        Assert.Empty(tracker.GetMemoryHotspots());
        Assert.Empty(tracker.GetNetworkHotspots());
        Assert.Empty(tracker.GetStorageHotspots());
        Assert.Empty(tracker.GetMetricsByCategory());
    }

    /// <summary>
    /// @adversarial @category boundary @severity medium
    /// @description OperationMetricsが記録なしの状態でAverageが0を返すこと
    /// @expected InvocationCount=0のときゼロ除算せずTimeSpan.Zeroが返る
    /// </summary>
    [Fact]
    public void OperationMetrics_NoSamples_AveragesAreZero()
    {
        var metrics = new OperationMetrics("test-op", "TestCat");

        Assert.Equal(0, metrics.InvocationCount);
        Assert.Null(metrics.LastSample);
        Assert.Equal(TimeSpan.Zero, metrics.AverageDuration);
        Assert.Equal(TimeSpan.Zero, metrics.AverageCpuTime);
        Assert.Empty(metrics.GetRecentSamples());
    }

    /// <summary>
    /// @adversarial @category boundary @severity high
    /// @description GetDurationHotspotsにtopN=0を渡しても空リストが返ること
    /// @expected 例外ではなく空リストが返却される
    /// </summary>
    [Fact]
    public void GetHotspots_TopNZero_ReturnsEmpty()
    {
        var tracker = new OperationTracker();
        using (tracker.BeginScope("op1")) { }

        Assert.Empty(tracker.GetDurationHotspots(0));
        Assert.Empty(tracker.GetCpuHotspots(0));
        Assert.Empty(tracker.GetMemoryHotspots(0));
        Assert.Empty(tracker.GetNetworkHotspots(0));
        Assert.Empty(tracker.GetStorageHotspots(0));
    }

    // ───────────────────────────────────
    // 2. 並行性・レースコンディション (Concurrency Chaos)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category concurrency @severity critical
    /// @description 複数スレッドが同時にBeginScope/Disposeしてもクラッシュしないこと
    /// @expected 全スコープが正常に記録され、InvocationCountがスレッド数と一致する
    /// </summary>
    [Fact]
    public void BeginScope_ConcurrentThreads_AllRecorded()
    {
        var tracker = new OperationTracker();
        const int threadCount = 10;

        // 各スレッドが独立してスコープを作成・Dispose（Process.GetCurrentProcess()が重いため少数に）
        var tasks = Enumerable.Range(0, threadCount).Select(_ => Task.Run(() =>
        {
            using (tracker.BeginScope("concurrent-op"))
            {
                Thread.SpinWait(100);
            }
        })).ToArray();

        Task.WaitAll(tasks);

        var metrics = tracker.GetMetrics("concurrent-op");
        Assert.NotNull(metrics);
        Assert.Equal(threadCount, metrics!.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category concurrency @severity high
    /// @description 複数スレッドが同時にRecordNetworkIOしても値が失われないこと
    /// @expected Interlocked加算により全スレッドの値が正確に合算される
    /// </summary>
    [Fact]
    public void RecordNetworkIO_ConcurrentAdds_ValuesPreserved()
    {
        var tracker = new OperationTracker();
        const int threadCount = 50;
        const long perThread = 1000;
        using var startSignal = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, threadCount).Select(_ => Task.Run(() =>
        {
            startSignal.Wait();
            tracker.RecordNetworkIO(perThread, perThread);
            // 検証用に、OS 実測値が混ざらないストレージ書き込み側にも同量を記録する
            tracker.RecordStorageIO(0, perThread);
        })).ToArray();

        Thread.Sleep(50);
        startSignal.Set();
        Task.WaitAll(tasks);

        // 互換 API を呼んでも OS 値は混入せず、明示記録分は既に反映済みである。
        tracker.UpdateCounterSnapshot();

        // Interlocked 加算により全スレッド分が正確に合算されていることを検証する。
        // 通常の += に書き換えるとロストアップデートでこのアサーションが落ちる。
        // ネットワーク／ストレージのどちらも明示記録分だけなので厳密比較できる。
        Assert.Equal(threadCount * perThread, tracker.GetStorageCounters().Write);
        Assert.Equal(threadCount * perThread, tracker.GetNetworkCounters().Read);
    }

    /// <summary>
    /// 互換用 UpdateCounterSnapshot がマシン全体のネットワーク量や WorkingSet を取り込まないこと。
    /// </summary>
    [Fact]
    public void UpdateCounterSnapshot_WithoutExplicitRecords_LeavesIoAtZero()
    {
        var tracker = new OperationTracker();

        tracker.UpdateCounterSnapshot();

        Assert.Equal((0L, 0L), tracker.GetNetworkCounters());
        Assert.Equal((0L, 0L), tracker.GetStorageCounters());
    }

    /// <summary>
    /// 並行する論理スコープの明示 I/O が互いのサンプルへ混入しないこと。
    /// </summary>
    [Fact]
    public async Task ConcurrentScopes_ExplicitIo_IsAttributedToEachLogicalScope()
    {
        var tracker = new OperationTracker();
        using var bothStarted = new CountdownEvent(2);

        var first = Task.Run(() =>
        {
            using (tracker.BeginScope("first"))
            {
                bothStarted.Signal();
                bothStarted.Wait(TestContext.Current.CancellationToken);
                tracker.RecordNetworkIO(10, 20);
                tracker.RecordStorageIO(30, 40);
            }
        }, TestContext.Current.CancellationToken);

        var second = Task.Run(() =>
        {
            using (tracker.BeginScope("second"))
            {
                bothStarted.Signal();
                bothStarted.Wait(TestContext.Current.CancellationToken);
                tracker.RecordNetworkIO(100, 200);
                tracker.RecordStorageIO(300, 400);
            }
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(first, second);

        var firstSample = tracker.GetMetrics("first")!.LastSample!;
        Assert.Equal(10, firstSample.NetworkBytesRead);
        Assert.Equal(20, firstSample.NetworkBytesWritten);
        Assert.Equal(30, firstSample.StorageBytesRead);
        Assert.Equal(40, firstSample.StorageBytesWritten);

        var secondSample = tracker.GetMetrics("second")!.LastSample!;
        Assert.Equal(100, secondSample.NetworkBytesRead);
        Assert.Equal(200, secondSample.NetworkBytesWritten);
        Assert.Equal(300, secondSample.StorageBytesRead);
        Assert.Equal(400, secondSample.StorageBytesWritten);
    }

    /// <summary>
    /// @adversarial @category concurrency @severity high
    /// @description 複数スレッドがOperationMetrics.RecordSampleを同時に呼んでも集計が壊れないこと
    /// @expected lockにより全サンプルが正確に記録される
    /// </summary>
    [Fact]
    public void OperationMetrics_ConcurrentRecordSample_CountIsAccurate()
    {
        var metrics = new OperationMetrics("conc-metrics", "Test");
        const int threadCount = 50;
        using var startSignal = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, threadCount).Select(i => Task.Run(() =>
        {
            startSignal.Wait();
            var sample = new OperationSample(
                Timestamp: DateTimeOffset.Now,
                Duration: TimeSpan.FromMilliseconds(i),
                CpuTime: TimeSpan.FromMilliseconds(i),
                MemoryDeltaBytes: i * 100,
                NetworkBytesRead: i,
                NetworkBytesWritten: i,
                StorageBytesRead: i,
                StorageBytesWritten: i,
                GpuUsagePercent: 0
            );
            metrics.RecordSample(sample);
        })).ToArray();

        Thread.Sleep(50);
        startSignal.Set();
        Task.WaitAll(tasks);

        Assert.Equal(threadCount, metrics.InvocationCount);
        Assert.NotNull(metrics.LastSample);
    }

    /// <summary>
    /// @adversarial @category concurrency @severity high
    /// @description GetAllMetrics中に別スレッドがスコープをDisposeしてもクラッシュしないこと
    /// @expected ConcurrentDictionaryにより安全に列挙できる
    /// </summary>
    [Fact]
    public void GetAllMetrics_ConcurrentWithScopeDispose_NoCrash()
    {
        var tracker = new OperationTracker();

        // 先にいくつかメトリクスを作成（Process.GetCurrentProcess()が重いためスコープ生成は少数に）
        for (int i = 0; i < 5; i++)
        {
            using (tracker.BeginScope($"op-{i}")) { }
        }

        // バックグラウンドで既存メトリクスへのRecordSampleを継続実行
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var writer = Task.Run(() =>
        {
            while (!cts.Token.IsCancellationRequested)
            {
                // BeginScope の代わりに RecordSample を直接呼ぶことでプロセスハンドル取得を回避
                var sample = new OperationSample(DateTimeOffset.Now, TimeSpan.FromTicks(1), TimeSpan.Zero, 0, 0, 0, 0, 0, 0);
                tracker.RecordSample($"op-{Random.Shared.Next(5)}", "General", sample);
            }
        }, cts.Token);

        // メインスレッドで繰り返し読み取り
        for (int i = 0; i < 50; i++)
        {
            var allMetrics = tracker.GetAllMetrics();
            var hotspots = tracker.GetDurationHotspots();
            var byCategory = tracker.GetMetricsByCategory();
            // クラッシュしなければOK
        }

        cts.Cancel();
        try { writer.Wait(); } catch (AggregateException) { }
    }

    // ───────────────────────────────────
    // 3. リソース枯渇 (Resource Exhaustion)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category resource @severity high
    /// @description MaxSamples（500）を正確に超えた場合に古いサンプルが削除されること
    /// @expected キューが500件を超えず、最も古いサンプルが除去される
    /// </summary>
    [Fact]
    public void OperationMetrics_ExceedsMaxSamples_OldestDropped()
    {
        var metrics = new OperationMetrics("overflow-op");
        const int totalSamples = 600;

        for (int i = 0; i < totalSamples; i++)
        {
            var sample = new OperationSample(
                Timestamp: DateTimeOffset.Now.AddSeconds(i),
                Duration: TimeSpan.FromMilliseconds(i),
                CpuTime: TimeSpan.Zero,
                MemoryDeltaBytes: i,
                NetworkBytesRead: 0,
                NetworkBytesWritten: 0,
                StorageBytesRead: 0,
                StorageBytesWritten: 0,
                GpuUsagePercent: 0
            );
            metrics.RecordSample(sample);
        }

        var recent = metrics.GetRecentSamples();
        Assert.Equal(500, recent.Count);
        Assert.Equal(totalSamples, metrics.InvocationCount);

        // 最も古いサンプルはindex 100のもの（0-99は削除済み）
        Assert.Equal(100, recent[0].MemoryDeltaBytes);
    }

    // ───────────────────────────────────
    // 4. 状態遷移の矛盾 (State Transition Assault)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category state @severity critical
    /// @description ProfilingScopeをDisposeを2回呼んでも二重記録されないこと
    /// @expected _disposedフラグにより2回目のDisposeは何もしない
    /// </summary>
    [Fact]
    public void ProfilingScope_DoubleDispose_RecordsOnlyOnce()
    {
        var tracker = new OperationTracker();
        var scope = tracker.BeginScope("double-dispose");

        scope.Dispose();
        scope.Dispose(); // 2回目

        var metrics = tracker.GetMetrics("double-dispose");
        Assert.NotNull(metrics);
        Assert.Equal(1, metrics.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category state @severity high
    /// @description Tracker.Clear後にまだDisposeされていないスコープをDisposeしてもクラッシュしないこと
    /// @expected スコープはトラッカーのRecordSampleを呼び、新しいメトリクスエントリが作成される
    /// </summary>
    [Fact]
    public void ProfilingScope_DisposeAfterTrackerClear_DoesNotCrash()
    {
        var tracker = new OperationTracker();
        var scope = tracker.BeginScope("orphan-scope");

        tracker.Clear(); // スコープ実行中にトラッカーをクリア

        scope.Dispose(); // クリア後にDispose

        // Clearで辞書が消えた後もRecordSampleが新エントリを作成する
        var metrics = tracker.GetMetrics("orphan-scope");
        Assert.NotNull(metrics);
        Assert.Equal(1, metrics.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category state @severity high
    /// @description ResetAll後に同じ操作名でスコープを作成した場合に正しく累積されること
    /// @expected ResetAll後のカウントは新規スコープ分のみ
    /// </summary>
    [Fact]
    public void ResetAll_ThenNewScope_CountsFromZero()
    {
        var tracker = new OperationTracker();

        using (tracker.BeginScope("reset-test")) { }
        using (tracker.BeginScope("reset-test")) { }

        Assert.Equal(2, tracker.GetMetrics("reset-test")!.InvocationCount);

        tracker.ResetAll();

        Assert.Equal(0, tracker.GetMetrics("reset-test")!.InvocationCount);

        using (tracker.BeginScope("reset-test")) { }

        Assert.Equal(1, tracker.GetMetrics("reset-test")!.InvocationCount);

        // Reset後の記録は新しい初期状態から累積されること
        var metrics = tracker.GetMetrics("reset-test")!;
        metrics.Reset();
        var postResetSample = new OperationSample(
            DateTimeOffset.Now, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(3),
            4096, 100, 200, 300, 400, 0);
        metrics.RecordSample(postResetSample);

        Assert.Equal(1, metrics.InvocationCount);
        Assert.Equal(TimeSpan.FromSeconds(5), metrics.TotalDuration);
        Assert.Equal(TimeSpan.FromSeconds(3), metrics.TotalCpuTime);
        Assert.Equal(4096, metrics.TotalMemoryDelta);
        Assert.Same(postResetSample, metrics.LastSample);
    }

    /// <summary>
    /// @adversarial @category state @severity medium
    /// @description OperationMetrics.Reset後にGetRecentSamplesが空を返すこと
    /// @expected Reset後はサンプル履歴もカウンターも全てゼロ
    /// </summary>
    [Fact]
    public void OperationMetrics_Reset_ClearsEverything()
    {
        var metrics = new OperationMetrics("reset-metrics");
        var sample = new OperationSample(
            Timestamp: DateTimeOffset.Now,
            Duration: TimeSpan.FromSeconds(1),
            CpuTime: TimeSpan.FromMilliseconds(500),
            MemoryDeltaBytes: 1024,
            NetworkBytesRead: 100,
            NetworkBytesWritten: 200,
            StorageBytesRead: 300,
            StorageBytesWritten: 400,
            GpuUsagePercent: 50
        );
        metrics.RecordSample(sample);

        Assert.Equal(1, metrics.InvocationCount);

        metrics.Reset();

        Assert.Equal(0, metrics.InvocationCount);
        Assert.Null(metrics.LastSample);
        Assert.Equal(TimeSpan.Zero, metrics.TotalDuration);
        Assert.Equal(TimeSpan.Zero, metrics.TotalCpuTime);
        Assert.Equal(0, metrics.TotalMemoryDelta);
        Assert.Equal(0, metrics.TotalNetworkBytesRead);
        Assert.Equal(0, metrics.TotalNetworkBytesWritten);
        Assert.Equal(0, metrics.TotalStorageBytesRead);
        Assert.Equal(0, metrics.TotalStorageBytesWritten);
        Assert.Equal(TimeSpan.Zero, metrics.MaxDuration);
        Assert.Equal(TimeSpan.Zero, metrics.MaxCpuTime);
        Assert.Equal(0, metrics.MaxMemoryDelta);
        Assert.Empty(metrics.GetRecentSamples());
        Assert.Equal(TimeSpan.Zero, metrics.AverageDuration);
        Assert.Equal(TimeSpan.Zero, metrics.AverageCpuTime);
    }

    // ───────────────────────────────────
    // 5. 型パンチ・極端値 (Type Punch)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category type @severity medium
    /// @description 負のMemoryDeltaBytesサンプルでMaxMemoryDeltaが正しく更新されること
    /// @expected 負値はMaxMemoryDelta（初期値0）より小さいので最大値は更新されない
    /// </summary>
    [Fact]
    public void OperationMetrics_NegativeMemoryDelta_MaxNotUpdated()
    {
        var metrics = new OperationMetrics("neg-memory");
        var sample = new OperationSample(
            Timestamp: DateTimeOffset.Now,
            Duration: TimeSpan.FromMilliseconds(10),
            CpuTime: TimeSpan.Zero,
            MemoryDeltaBytes: -8192,
            NetworkBytesRead: 0, NetworkBytesWritten: 0,
            StorageBytesRead: 0, StorageBytesWritten: 0,
            GpuUsagePercent: 0
        );

        metrics.RecordSample(sample);

        // MaxMemoryDelta の初期値は 0、-8192 は 0 より小さいので更新されない
        Assert.Equal(0, metrics.MaxMemoryDelta);
        // ただし TotalMemoryDelta は正しく負値になる
        Assert.Equal(-8192, metrics.TotalMemoryDelta);
    }

    // ───────────────────────────────────
    // 6. カオス・環境異常 (Chaos / Environment)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category chaos @severity high
    /// @description MetricsUpdatedイベントハンドラが例外を投げてもトラッカーがクラッシュしないこと
    /// @expected イベント例外が握りつぶされ、スコープの記録は正常に完了する
    /// </summary>
    [Fact]
    public void MetricsUpdated_HandlerThrows_TrackerSurvives()
    {
        var tracker = new OperationTracker();
        int eventCount = 0;

        tracker.MetricsUpdated += (_, _) =>
        {
            Interlocked.Increment(ref eventCount);
            throw new InvalidOperationException("意図的な例外");
        };

        // イベントハンドラが例外を投げてもクラッシュしないこと
        using (tracker.BeginScope("event-throw")) { }
        using (tracker.BeginScope("event-throw")) { }

        Assert.Equal(2, tracker.GetMetrics("event-throw")!.InvocationCount);
        Assert.Equal(2, eventCount);
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description Measure<T>の中で例外が発生した場合にスコープが正しくDisposeされること
    /// @expected using文により例外発生時でもスコープがDispose・記録される
    /// </summary>
    [Fact]
    public void Measure_ActionThrows_ScopeStillRecorded()
    {
        var tracker = new OperationTracker();

        Assert.Throws<InvalidOperationException>(() =>
        {
            tracker.Measure<int>("throw-measure", () => throw new InvalidOperationException("boom"));
        });

        // using文の保証によりスコープはDispose済み → メトリクスに記録されている
        var metrics = tracker.GetMetrics("throw-measure");
        Assert.NotNull(metrics);
        Assert.Equal(1, metrics.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description MeasureAsync内で例外が発生した場合にスコープが正しくDisposeされること
    /// @expected 非同期版でもusing文によりスコープが正しく記録される
    /// </summary>
    [Fact]
    public async Task MeasureAsync_ActionThrows_ScopeStillRecorded()
    {
        var tracker = new OperationTracker();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await tracker.MeasureAsync<int>("throw-async", () => throw new InvalidOperationException("async boom"));
        });

        var metrics = tracker.GetMetrics("throw-async");
        Assert.NotNull(metrics);
        Assert.Equal(1, metrics.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description Clear直後にBeginScopeした場合にカウンターがゼロベースになること
    /// @expected Clear後の手動IOカウンターは0から再開、新しいメトリクスが生成される
    /// </summary>
    [Fact]
    public void Clear_ThenBeginScope_FreshState()
    {
        var tracker = new OperationTracker();

        tracker.RecordNetworkIO(999, 888);
        tracker.RecordStorageIO(777, 666);
        using (tracker.BeginScope("pre-clear")) { }

        tracker.Clear();

        Assert.Null(tracker.GetMetrics("pre-clear"));
        Assert.Empty(tracker.GetAllMetrics());

        using (tracker.BeginScope("post-clear")) { }

        var metrics = tracker.GetMetrics("post-clear");
        Assert.NotNull(metrics);
        Assert.Equal(1, metrics.InvocationCount);
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description GetMetricsByCategoryが複数カテゴリを正しくグループ化すること
    /// @expected 各カテゴリに対応する操作のみが含まれる
    /// </summary>
    [Fact]
    public void GetMetricsByCategory_MultipleCategories_GroupedCorrectly()
    {
        var tracker = new OperationTracker();

        using (tracker.BeginScope("db-query", "Database")) { }
        using (tracker.BeginScope("api-call", "Network")) { }
        using (tracker.BeginScope("db-insert", "Database")) { }

        var byCategory = tracker.GetMetricsByCategory();

        Assert.Equal(2, byCategory.Count);
        Assert.True(byCategory.ContainsKey("Database"));
        Assert.True(byCategory.ContainsKey("Network"));
        Assert.Equal(2, byCategory["Database"].Count);
        Assert.Equal(1, byCategory["Network"].Count);
    }
}
