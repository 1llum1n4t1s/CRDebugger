using CRDebugger.Core.Logging;

namespace CRDebugger.Core.Tests;

/// <summary>
/// RichTextParser の嫌がらせテスト
/// </summary>
public sealed class RichTextBuilderAndParserAdversarialTests
{
    // ───────────────────────────────────
    // 🗡️ 境界値・極端入力 (Boundary Assault)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category boundary @severity critical
    /// @description 空文字列をパースすると空リストが返ること
    /// @expected 要素数0のリスト
    /// </summary>
    [Fact]
    public void Parse_EmptyString_ReturnsEmptyList()
    {
        var result = RichTextParser.Parse("");
        Assert.Empty(result);
    }

    /// <summary>
    /// @adversarial @category boundary @severity high
    /// @description 特殊文字を含むテキストがタグ内外で壊れず、エンティティ風文字列もデコードされないこと
    /// @expected 各スパンのテキストがそのまま保持され、太字は &lt;b&gt; 内のスパンだけになる
    /// </summary>
    [Theory]
    // サロゲートペア (U+1F4A5 = COLLISION SYMBOL)
    [InlineData("<b>\U0001F4A5explosion\U0001F4A5</b>", new[] { "\U0001F4A5explosion\U0001F4A5" }, 0)]
    // ゼロ幅文字: ZWSP(U+200B) + ZWJ(U+200D) + ZWNJ(U+200C)
    [InlineData("a\U0000200Bb\U0000200Dc\U0000200Ce", new[] { "a\U0000200Bb\U0000200Dc\U0000200Ce" }, -1)]
    // HTMLエンティティ風
    [InlineData("<b>&amp;&lt;&gt;&quot;</b>", new[] { "&amp;&lt;&gt;&quot;" }, 0)]
    // RTL制御文字: RLM(U+200F) + LRM(U+200E) + RLE(U+202B)
    [InlineData(
        "<b>\U0000200Fright\U0000200Eleft\U0000202Bbidi</b>",
        new[] { "\U0000200Fright\U0000200Eleft\U0000202Bbidi" },
        0)]
    // null バイト
    [InlineData("before\0<b>mid\0dle</b>after\0", new[] { "before\0", "mid\0dle", "after\0" }, 1)]
    public void Parse_SpecialCharacters_Preserved(string markup, string[] expectedTexts, int boldIndex)
    {
        var result = RichTextParser.Parse(markup);

        Assert.Equal(expectedTexts, result.Select(s => s.Text));
        for (var i = 0; i < result.Count; i++)
            Assert.Equal(i == boldIndex, result[i].IsBold);
    }

    /// <summary>
    /// @adversarial @category boundary @severity high
    /// @description 深くネストされたタグが正しく装飾状態を追跡すること
    /// @expected 太字+斜体+色の組み合わせが正しく反映される
    /// </summary>
    [Fact]
    public void Parse_DeeplyNestedTags_TracksState()
    {
        var markup = "<b><i><color=#FF0000>deep</color></i></b>plain";
        var result = RichTextParser.Parse(markup);
        Assert.Equal(2, result.Count);

        // 最内部: 太字+斜体+赤色
        Assert.Equal("deep", result[0].Text);
        Assert.True(result[0].IsBold);
        Assert.True(result[0].IsItalic);
        Assert.Equal(0xFFFF0000u, result[0].ForegroundColor);

        // タグ閉じ後: 装飾なし
        Assert.Equal("plain", result[1].Text);
        Assert.False(result[1].IsBold);
        Assert.False(result[1].IsItalic);
        Assert.Null(result[1].ForegroundColor);
    }

    // ───────────────────────────────────
    // 💀 リソース枯渇 (Resource Exhaustion)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category resource @severity critical
    /// @description 100KB超のマークアップ文字列をパースしても破綻しないこと
    /// @expected メモリ不足やタイムアウトなく正常にパースされる
    /// </summary>
    [Fact]
    public void Parse_HugeMarkup_100KB_CompletesSuccessfully()
    {
        // 約120KBのマークアップを生成
        var chunk = "<b>hello</b><i>world</i>";
        var repeatCount = 5000;
        var markup = string.Concat(Enumerable.Repeat(chunk, repeatCount));
        Assert.True(markup.Length > 100_000);

        var result = RichTextParser.Parse(markup);

        // 各チャンクから2スパン生成されるので合計10000スパン
        Assert.Equal(repeatCount * 2, result.Count);
        Assert.Equal("hello", result[0].Text);
        Assert.True(result[0].IsBold);
        Assert.Equal("world", result[1].Text);
        Assert.True(result[1].IsItalic);
    }

    /// <summary>
    /// @adversarial @category resource @severity high
    /// @description 数千レベルの開きタグネストが Stack Overflow を起こさないこと
    /// @expected パーサーは再帰でなくループ実装のため正常完了する
    /// </summary>
    [Fact]
    public void Parse_ThousandsOfNestedBoldTags_NoStackOverflow()
    {
        var depth = 3000;
        var opens = string.Concat(Enumerable.Repeat("<b>", depth));
        var closes = string.Concat(Enumerable.Repeat("</b>", depth));
        var markup = opens + "innermost" + closes;

        var result = RichTextParser.Parse(markup);

        // テキストは1つだけ
        Assert.Single(result);
        Assert.Equal("innermost", result[0].Text);
        Assert.True(result[0].IsBold);
    }

    // ───────────────────────────────────
    // 🎭 型パンチ・不正入力 (Type Punching)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category type @severity critical
    /// @description 閉じ山括弧のないタグがリテラルテキストとして扱われること
    /// @expected '&lt;' から末尾までがプレーンテキストスパンになる
    /// </summary>
    [Fact]
    public void Parse_UnclosedAngleBracket_TreatedAsText()
    {
        var result = RichTextParser.Parse("hello<b");
        Assert.Equal(2, result.Count);
        Assert.Equal("hello", result[0].Text);
        Assert.Equal("<b", result[1].Text);
        Assert.False(result[1].IsBold); // タグとして処理されない
    }

    /// <summary>
    /// @adversarial @category type @severity high
    /// @description 不一致の閉じタグがあっても例外にならず装飾状態が適切に変化すること
    /// @expected /b が先に来ても bold が false になるだけで例外は発生しない
    /// </summary>
    [Fact]
    public void Parse_MismatchedClosingTag_NoException()
    {
        // 先に /b を閉じてからbを開く
        var result = RichTextParser.Parse("</b>text1<b>text2</b>");
        Assert.Equal(2, result.Count);

        // </b> はboldをfalseにする（既にfalseなので変化なし）
        Assert.Equal("text1", result[0].Text);
        Assert.False(result[0].IsBold);

        Assert.Equal("text2", result[1].Text);
        Assert.True(result[1].IsBold);
    }

    /// <summary>
    /// @adversarial @category type @severity critical
    /// @description 不正な16進数カラー値が無視されること
    /// @expected color タグがあっても不正値ならForegroundColorはnull
    /// </summary>
    [Fact]
    public void Parse_InvalidHexColor_IgnoredGracefully()
    {
        // "ZZZZZZ" は16進数ではない
        var result = RichTextParser.Parse("<color=#ZZZZZZ>text</color>");
        Assert.Single(result);
        Assert.Equal("text", result[0].Text);
        Assert.Null(result[0].ForegroundColor);
    }

    /// <summary>
    /// @adversarial @category type @severity high
    /// @description カラーフォーマットの寛容性: #なし6桁、#付き8桁(AARRGGBB)が全て通ること
    /// @expected 全フォーマットが正常にパースされる
    /// </summary>
    [Fact]
    public void Parse_LenientColorFormats_AllParse()
    {
        // #RRGGBB 形式
        var r1 = RichTextParser.Parse("<color=#FF8800>a</color>");
        Assert.Equal(0xFFFF8800u, r1[0].ForegroundColor);

        // RRGGBB (#なし) 形式 — Trim('#') は何もしないので生の6桁hex
        var r2 = RichTextParser.Parse("<color=FF8800>a</color>");
        Assert.Equal(0xFFFF8800u, r2[0].ForegroundColor);

        // #AARRGGBB 形式 — Trim('#')で先頭#除去後8桁hex
        // 0xFF112233 を入力 → 0xFF000000 | 0xFF112233 = 0xFF112233
        var r3 = RichTextParser.Parse("<color=#FF112233>a</color>");
        Assert.NotNull(r3[0].ForegroundColor);
        // 8桁parseの結果: parsed=0xFF112233, 0xFF000000 | 0xFF112233 = 0xFF112233
        Assert.Equal(0xFF112233u, r3[0].ForegroundColor);
    }

    /// <summary>
    /// @adversarial @category type @severity high
    /// @description XSS風の入力が安全にテキストとして処理されること
    /// @expected scriptタグ等が未知タグとして無視され、テキスト部分のみ残る
    /// </summary>
    [Fact]
    public void Parse_XssLikeInput_TreatedSafely()
    {
        var markup = "<script>alert('xss')</script><b>safe</b>";
        var result = RichTextParser.Parse(markup);

        // <script> は未知タグなので無視、alert('xss') はテキスト
        // </script> も未知タグなので無視、<b>safe</b> は太字
        Assert.Equal(2, result.Count);
        Assert.Equal("alert('xss')", result[0].Text);
        Assert.Equal("safe", result[1].Text);
        Assert.True(result[1].IsBold);
    }

    /// <summary>
    /// @adversarial @category type @severity medium
    /// @description タグ名の大文字小文字が混在していても正しくパースされること
    /// @expected タグ名はcase-insensitiveで処理される
    /// </summary>
    [Fact]
    public void Parse_MixedCaseTags_ParsedCaseInsensitive()
    {
        var result = RichTextParser.Parse("<B>bold<I>both</I></B><COLOR=#00FF00>green</COLOR>");
        Assert.Equal(3, result.Count);

        Assert.Equal("bold", result[0].Text);
        Assert.True(result[0].IsBold);
        Assert.False(result[0].IsItalic);

        Assert.Equal("both", result[1].Text);
        Assert.True(result[1].IsBold);
        Assert.True(result[1].IsItalic);

        Assert.Equal("green", result[2].Text);
        Assert.False(result[2].IsBold);
        Assert.False(result[2].IsItalic);
        Assert.Equal(0xFF00FF00u, result[2].ForegroundColor);
    }

    // ───────────────────────────────────
    // 🌪️ カオス・異常環境 (Chaos)
    // ───────────────────────────────────

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description タグ内にスペースが含まれていてもTrimで処理されること
    /// @expected タグ名の前後スペースが除去されて正しく認識される
    /// </summary>
    [Fact]
    public void Parse_TagsWithWhitespace_TrimmedAndParsed()
    {
        var result = RichTextParser.Parse("< b >bold</ b >");
        Assert.Single(result);
        Assert.Equal("bold", result[0].Text);
        Assert.True(result[0].IsBold);
    }

    /// <summary>
    /// @adversarial @category chaos @severity medium
    /// @description 連続する山括弧ペアが空タグとして処理されテキストに影響しないこと
    /// @expected 空タグ &lt;&gt; は未知タグとして無視される
    /// </summary>
    [Fact]
    public void Parse_EmptyAngleBrackets_IgnoredAsUnknownTag()
    {
        var result = RichTextParser.Parse("a<>b<>c");
        // <> の間は空文字列 → 未知タグとして無視
        // テキスト: "a", "b", "c"
        Assert.Equal(3, result.Count);
        Assert.Equal("a", result[0].Text);
        Assert.Equal("b", result[1].Text);
        Assert.Equal("c", result[2].Text);
    }

    /// <summary>
    /// @adversarial @category chaos @severity high
    /// @description 閉じタグなしで終わるマークアップでも全テキストが回収されること
    /// @expected 装飾状態が開いたまま終了してもテキストは失われない
    /// </summary>
    [Fact]
    public void Parse_UnclosedTagsAtEnd_TextNotLost()
    {
        var result = RichTextParser.Parse("<b><i><color=#00AAFF>all styled but never closed");
        Assert.Single(result);
        Assert.Equal("all styled but never closed", result[0].Text);
        Assert.True(result[0].IsBold);
        Assert.True(result[0].IsItalic);
        Assert.Equal(0xFF00AAFFu, result[0].ForegroundColor);
    }
}
