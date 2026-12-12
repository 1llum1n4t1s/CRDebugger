using CRDebugger.Core.Options.Attributes;

namespace CRDebugger.Core.Options;

/// <summary>
/// コードから直接オプションを動的に定義するコンテナ。
/// リフレクションを使わずに、メソッドチェーンで型安全にオプションを登録できる。
/// 登録後は <see cref="OptionsEngine"/> に渡して UI に表示する。
/// </summary>
public sealed class DynamicOptionContainer
{
    /// <summary>動的に追加されたオプション記述子の内部リスト</summary>
    private readonly List<OptionDescriptor> _options = new();

    /// <summary>動的に追加されたアクション記述子の内部リスト</summary>
    private readonly List<ActionDescriptor> _actions = new();

    /// <summary>このコンテナに属するオプション・アクションのカテゴリ名</summary>
    private readonly string _category;

    /// <summary>
    /// <see cref="DynamicOptionContainer"/> のインスタンスを生成する。
    /// </summary>
    /// <param name="category">オプションのカテゴリ名（省略時は "Dynamic"）</param>
    public DynamicOptionContainer(string category = "Dynamic")
    {
        _category = category;
    }

    /// <summary>動的に定義されたオプション一覧（OptionsEngine からの読み取り専用アクセス用）</summary>
    internal IReadOnlyList<OptionDescriptor> Options => _options;

    /// <summary>動的に定義されたアクション一覧（OptionsEngine からの読み取り専用アクセス用）</summary>
    internal IReadOnlyList<ActionDescriptor> Actions => _actions;

    /// <summary>
    /// bool 型オプションを追加する。
    /// UI ではトグルスイッチ（チェックボックス）として表示される。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddBool(string name, Func<bool> getter, Action<bool> setter,
        int sortOrder = 0, string? description = null)
    {
        // null → false にフォールバック（UI が null を送ることがあるため）
        return AddOption(name, OptionKind.Boolean, getter, v => setter((bool)(v ?? false)),
            null, null, 0, sortOrder, description);
    }

    /// <summary>
    /// int 型オプションを追加する。
    /// min/max を指定するとスライダー付き数値入力として表示され、省略するとテキスト入力になる。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="min">数値入力の最小値（省略可。max と両方指定で範囲制約が有効になる）</param>
    /// <param name="max">数値入力の最大値（省略可。min と両方指定で範囲制約が有効になる）</param>
    /// <param name="step">数値入力のステップ値（1 目盛りの増減量。デフォルト: 1）</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddInt(string name, Func<int> getter, Action<int> setter,
        double? min = null, double? max = null, double step = 1, int sortOrder = 0,
        string? description = null)
    {
        return AddOption(name, OptionKind.Integer, getter, v => setter(Convert.ToInt32(v)),
            min, max, step, sortOrder, description);
    }

    /// <summary>
    /// float 型オプションを追加する。
    /// min/max を指定するとスライダー付き数値入力として表示され、省略するとテキスト入力になる。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="min">数値入力の最小値（省略可。max と両方指定で範囲制約が有効になる）</param>
    /// <param name="max">数値入力の最大値（省略可。min と両方指定で範囲制約が有効になる）</param>
    /// <param name="step">数値入力のステップ値（1 目盛りの増減量。デフォルト: 0.1）</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddFloat(string name, Func<float> getter, Action<float> setter,
        double? min = null, double? max = null, double step = 0.1, int sortOrder = 0,
        string? description = null)
    {
        return AddOption(name, OptionKind.Float, getter, v => setter(Convert.ToSingle(v)),
            min, max, step, sortOrder, description);
    }

    /// <summary>
    /// long 型オプションを追加する (#B3-012)。
    /// int の範囲を超える整数値（タイムスタンプ・ID・ファイルサイズ等）の動的登録に使用する。
    /// min/max を指定するとスライダー付き数値入力として表示され、省略するとテキスト入力になる。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="min">数値入力の最小値（省略可。max と両方指定で範囲制約が有効になる）</param>
    /// <param name="max">数値入力の最大値（省略可。min と両方指定で範囲制約が有効になる）</param>
    /// <param name="step">数値入力のステップ値（1 目盛りの増減量。デフォルト: 1）</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddLong(string name, Func<long> getter, Action<long> setter,
        double? min = null, double? max = null, double step = 1, int sortOrder = 0,
        string? description = null)
    {
        return AddOption(name, OptionKind.Integer, getter, v => setter(Convert.ToInt64(v)),
            min, max, step, sortOrder, description);
    }

    /// <summary>
    /// double 型オプションを追加する (#B3-012)。
    /// float では精度が不足する物理シミュレーション・統計・座標等の動的登録に使用する。
    /// min/max を指定するとスライダー付き数値入力として表示され、省略するとテキスト入力になる。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="min">数値入力の最小値（省略可。max と両方指定で範囲制約が有効になる）</param>
    /// <param name="max">数値入力の最大値（省略可。min と両方指定で範囲制約が有効になる）</param>
    /// <param name="step">数値入力のステップ値（1 目盛りの増減量。デフォルト: 0.1）</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddDouble(string name, Func<double> getter, Action<double> setter,
        double? min = null, double? max = null, double step = 0.1, int sortOrder = 0,
        string? description = null)
    {
        return AddOption(name, OptionKind.Float, getter, v => setter(Convert.ToDouble(v)),
            min, max, step, sortOrder, description);
    }

    /// <summary>
    /// string 型オプションを追加する。
    /// UI ではテキスト入力ボックスとして表示される。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">値を設定するデリゲート</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddString(string name, Func<string?> getter, Action<string?> setter,
        int sortOrder = 0, string? description = null)
    {
        return AddOption(name, OptionKind.String, getter, v => setter(v?.ToString()),
            null, null, 0, sortOrder, description);
    }

    /// <summary>
    /// カラーピッカーオプションを追加する。
    /// 値は "#RRGGBB" 形式の文字列として扱われる。
    /// UI ではカラースウォッチ＋HEXテキスト入力として表示される。
    /// </summary>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="getter">現在値を取得するデリゲート（"#RRGGBB" 形式の文字列）</param>
    /// <param name="setter">値を設定するデリゲート（"#RRGGBB" 形式の文字列）</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddColor(string name, Func<string?> getter, Action<string?> setter,
        int sortOrder = 0, string? description = null)
    {
        return AddOption(name, OptionKind.Color, getter, v => setter(v?.ToString()),
            null, null, 0, sortOrder, description);
    }

    /// <summary>
    /// 型付き getter/setter から <see cref="OptionDescriptor"/> を生成して登録する共通処理。
    /// min / max が両方指定された場合だけ範囲制約（<see cref="CRRangeAttribute"/>）を設定する。
    /// </summary>
    /// <typeparam name="T">オプション値の型（<see cref="OptionDescriptor.ValueType"/> になる）</typeparam>
    /// <param name="name">オプション名（UI に表示される名前）</param>
    /// <param name="kind">UI コントロールの種類</param>
    /// <param name="getter">現在値を取得するデリゲート</param>
    /// <param name="setter">UI からの <c>object?</c> を型変換して設定するデリゲート</param>
    /// <param name="min">数値入力の最小値（max と両方指定で範囲制約が有効になる）</param>
    /// <param name="max">数値入力の最大値（min と両方指定で範囲制約が有効になる）</param>
    /// <param name="step">数値入力のステップ値</param>
    /// <param name="sortOrder">カテゴリ内の表示順</param>
    /// <param name="description">UI に表示する説明テキスト</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    private DynamicOptionContainer AddOption<T>(string name, OptionKind kind, Func<T> getter,
        Action<object?> setter, double? min, double? max, double step, int sortOrder, string? description)
    {
        _options.Add(new OptionDescriptor
        {
            Id = $"Dynamic.{_category}.{name}",
            DisplayName = name,
            Category = _category,
            SortOrder = sortOrder,
            Kind = kind,
            ValueType = typeof(T),
            Getter = () => getter(),
            Setter = setter,
            Range = min.HasValue && max.HasValue ? new CRRangeAttribute(min.Value, max.Value) { Step = step } : null,
            Description = description,
        });
        return this;
    }

    /// <summary>
    /// 同期ボタンアクションを追加する。
    /// UI ではボタンとして表示され、押下時に <paramref name="execute"/> が実行される。
    /// 実行中はスピナーが表示され、完了後に成功/失敗のフィードバックアイコンが表示される。
    /// </summary>
    /// <param name="label">ボタンに表示するラベル</param>
    /// <param name="execute">ボタン押下時に実行する同期アクション</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddAction(string label, Action execute, int sortOrder = 0,
        string? description = null)
    {
        _actions.Add(new ActionDescriptor
        {
            Id = $"Dynamic.{_category}.{label}",
            Label = label,
            Category = _category,
            SortOrder = sortOrder,
            Execute = execute,
            ExecuteAsync = () => { execute(); return Task.CompletedTask; },
            Description = description,
        });
        return this;
    }

    /// <summary>
    /// 非同期ボタンアクションを追加する。
    /// UI ではボタンとして表示され、実行中はスピナーが表示される。
    /// Task が完了すると成功アイコン、例外が発生すると失敗アイコンが 2 秒間表示される。
    /// </summary>
    /// <param name="label">ボタンに表示するラベル</param>
    /// <param name="executeAsync">ボタン押下時に実行する非同期アクション</param>
    /// <param name="sortOrder">カテゴリ内の表示順（昇順。小さいほど先頭に表示される）</param>
    /// <param name="description">UI に表示する説明テキスト（省略可。null の場合は非表示）</param>
    /// <returns>メソッドチェーン用に自身を返す</returns>
    public DynamicOptionContainer AddAsyncAction(string label, Func<Task> executeAsync,
        int sortOrder = 0, string? description = null)
    {
        _actions.Add(new ActionDescriptor
        {
            Id = $"Dynamic.{_category}.{label}",
            Label = label,
            Category = _category,
            SortOrder = sortOrder,
            Execute = () => executeAsync(),
            ExecuteAsync = executeAsync,
            Description = description,
        });
        return this;
    }
}
