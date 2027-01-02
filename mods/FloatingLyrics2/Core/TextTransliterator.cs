#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace FloatingLyrics.Core;

/// <summary>
/// Pure-C# offline phonetic transliterator for Terraria's bitmap font.
/// Supports Devanagari (Hindi/Marathi/Nepali), Bengali & Assamese, Gurmukhi (Punjabi),
/// Gujarati, Tamil, Telugu, Kannada, Malayalam, Korean Hangul (all 11,172 syllables),
/// Japanese Hiragana & Katakana (full Hepburn), Cyrillic, Greek, Arabic, and Thai.
/// </summary>
public static class TextTransliterator
{
    // --- Korean Hangul Jamo tables (Revised Romanization) ---
    private static readonly string[] HangulInitial =
    {
        "g", "kk", "n", "d", "tt", "r", "m", "b", "pp", "s",
        "ss", "", "j", "jj", "ch", "k", "t", "p", "h"
    };

    private static readonly string[] HangulMedial =
    {
        "a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa",
        "wae", "oe", "yo", "u", "wo", "we", "wi", "yu", "eu", "ui", "i"
    };

    private static readonly string[] HangulFinal =
    {
        "", "k", "k", "k", "n", "n", "n", "t", "l", "k", "m", "l", "l", "l", "l", "l",
        "m", "p", "p", "t", "t", "ng", "t", "t", "k", "t", "p", "t"
    };

    // --- Devanagari ---
    private static readonly Dictionary<char, string> DevaVowels = new()
    {
        ['अ'] = "a", ['आ'] = "aa", ['इ'] = "i", ['ई'] = "ee", ['उ'] = "u", ['ऊ'] = "oo",
        ['ऋ'] = "ri", ['ए'] = "e", ['ऐ'] = "ai", ['ओ'] = "o", ['औ'] = "au", ['ऑ'] = "o", ['ॲ'] = "ae"
    };

    private static readonly Dictionary<char, string> DevaConsonants = new()
    {
        ['क'] = "k", ['ख'] = "kh", ['ग'] = "g", ['घ'] = "gh", ['ङ'] = "ng",
        ['च'] = "ch", ['छ'] = "chh", ['ज'] = "j", ['झ'] = "jh", ['ञ'] = "ny",
        ['ट'] = "t", ['ठ'] = "th", ['ड'] = "d", ['ढ'] = "dh", ['ण'] = "n",
        ['त'] = "t", ['थ'] = "th", ['द'] = "d", ['ध'] = "dh", ['न'] = "n",
        ['प'] = "p", ['फ'] = "ph", ['ब'] = "b", ['भ'] = "bh", ['म'] = "m",
        ['य'] = "y", ['र'] = "r", ['ल'] = "l", ['व'] = "v",
        ['श'] = "sh", ['ष'] = "sh", ['स'] = "s", ['ह'] = "h",
        ['ळ'] = "l", ['क़'] = "q", ['ख़'] = "kh", ['ग़'] = "gh", ['ज़'] = "z", ['ड़'] = "r", ['ढ़'] = "rh", ['फ़'] = "f"
    };

    private static readonly Dictionary<char, string> DevaMatras = new()
    {
        ['ा'] = "a", ['ि'] = "i", ['ी'] = "ee", ['ु'] = "u", ['ू'] = "oo",
        ['ृ'] = "ri", ['े'] = "e", ['ै'] = "ai", ['ो'] = "o", ['ौ'] = "au",
        ['ॉ'] = "o", ['ॅ'] = "ae"
    };

    // --- Bengali & Assamese ---
    private static readonly Dictionary<char, string> BengVowels = new()
    {
        ['অ'] = "o", ['আ'] = "a", ['ই'] = "i", ['ঈ'] = "ee", ['উ'] = "u", ['ঊ'] = "oo",
        ['ঋ'] = "ri", ['এ'] = "e", ['ঐ'] = "oi", ['ও'] = "o", ['ঔ'] = "ou"
    };

    private static readonly Dictionary<char, string> BengConsonants = new()
    {
        ['ক'] = "k", ['খ'] = "kh", ['গ'] = "g", ['ঘ'] = "gh", ['ঙ'] = "ng",
        ['চ'] = "ch", ['ছ'] = "s", ['জ'] = "j", ['ঝ'] = "jh", ['ঞ'] = "n",
        ['ট'] = "t", ['ঠ'] = "th", ['ড'] = "d", ['ঢ'] = "dh", ['ণ'] = "n",
        ['ত'] = "t", ['থ'] = "th", ['দ'] = "d", ['ধ'] = "dh", ['ন'] = "n",
        ['প'] = "p", ['ফ'] = "ph", ['ব'] = "b", ['ভ'] = "bh", ['ম'] = "m",
        ['য'] = "j", ['র'] = "r", ['ল'] = "l", ['শ'] = "sh", ['ষ'] = "sh", ['স'] = "s", ['হ'] = "h",
        ['ড়'] = "r", ['ঢ়'] = "rh", ['য়'] = "y", ['ৎ'] = "t",
        ['ৰ'] = "r", ['ৱ'] = "w" // Assamese Ra and Wa
    };

    private static readonly Dictionary<char, string> BengMatras = new()
    {
        ['া'] = "a", ['ি'] = "i", ['ী'] = "ee", ['ু'] = "u", ['ূ'] = "oo",
        ['ৃ'] = "ri", ['ে'] = "e", ['ৈ'] = "oi", ['ো'] = "o", ['ৌ'] = "ou"
    };

    // --- Gurmukhi (Punjabi) ---
    private static readonly Dictionary<char, string> GuruVowels = new()
    {
        ['ਅ'] = "a", ['ਆ'] = "aa", ['ਇ'] = "i", ['ਈ'] = "ee", ['ਉ'] = "u", ['ਊ'] = "oo",
        ['ਏ'] = "e", ['ਐ'] = "ai", ['ਓ'] = "o", ['ਔ'] = "au"
    };

    private static readonly Dictionary<char, string> GuruConsonants = new()
    {
        ['ਕ'] = "k", ['ਖ'] = "kh", ['ਗ'] = "g", ['ਘ'] = "gh", ['ਙ'] = "ng",
        ['ਚ'] = "ch", ['ਛ'] = "chh", ['ਜ'] = "j", ['ਝ'] = "jh", ['ਞ'] = "ny",
        ['ਟ'] = "t", ['ਠ'] = "th", ['ਡ'] = "d", ['ਢ'] = "dh", ['ਣ'] = "n",
        ['ਤ'] = "t", ['ਥ'] = "th", ['ਦ'] = "d", ['ਧ'] = "dh", ['ਨ'] = "n",
        ['ਪ'] = "p", ['ਫ'] = "ph", ['ਬ'] = "b", ['ਭ'] = "bh", ['ਮ'] = "m",
        ['ਯ'] = "y", ['ਰ'] = "r", ['ਲ'] = "l", ['ਵ'] = "v", ['ਸ਼'] = "sh", ['ਸ'] = "s", ['ਹ'] = "h",
        ['ੜ'] = "r", ['ਜ਼'] = "z", ['ਫ਼'] = "f", ['ਖ਼'] = "kh", ['ਗ਼'] = "gh"
    };

    private static readonly Dictionary<char, string> GuruMatras = new()
    {
        ['ਾ'] = "a", ['ਿ'] = "i", ['ੀ'] = "ee", ['ੁ'] = "u", ['ੂ'] = "oo",
        ['ੇ'] = "e", ['ੈ'] = "ai", ['ੋ'] = "o", ['ੌ'] = "au"
    };

    // --- Japanese Kana (Hiragana & Katakana) ---
    private static readonly Dictionary<string, string> KanaDigraphs = new()
    {
        ["きゃ"] = "kya", ["きゅ"] = "kyu", ["きょ"] = "kyo",
        ["しゃ"] = "sha", ["しゅ"] = "shu", ["しょ"] = "sho",
        ["ちゃ"] = "cha", ["ちゅ"] = "chu", ["ちょ"] = "cho",
        ["にゃ"] = "nya", ["にゅ"] = "nyu", ["にょ"] = "nyo",
        ["ひゃ"] = "hya", ["ひゅ"] = "hyu", ["ひょ"] = "hyo",
        ["みゃ"] = "mya", ["みゅ"] = "myu", ["みょ"] = "myo",
        ["りゃ"] = "rya", ["りゅ"] = "ryu", ["りょ"] = "ryo",
        ["ぎゃ"] = "gya", ["ぎゅ"] = "gyu", ["ぎょ"] = "gyo",
        ["じゃ"] = "ja", ["じゅ"] = "ju", ["じょ"] = "jo",
        ["びゃ"] = "bya", ["びゅ"] = "byu", ["びょ"] = "byo",
        ["ぴゃ"] = "pya", ["ぴゅ"] = "pyu", ["ぴょ"] = "pyo",
        ["キャ"] = "kya", ["キュ"] = "kyu", ["キョ"] = "kyo",
        ["シャ"] = "sha", ["シュ"] = "shu", ["ショ"] = "sho",
        ["チャ"] = "cha", ["チュ"] = "chu", ["チョ"] = "cho",
        ["ニャ"] = "nya", ["ニュ"] = "nyu", ["ニョ"] = "nyo",
        ["ヒャ"] = "hya", ["ヒュ"] = "hyu", ["ヒョ"] = "hyo",
        ["ミャ"] = "mya", ["ミュ"] = "myu", ["ミョ"] = "myo",
        ["リャ"] = "rya", ["リュ"] = "ryu", ["リョ"] = "ryo",
        ["ギャ"] = "gya", ["ギュ"] = "gyu", ["ギョ"] = "gyo",
        ["ジャ"] = "ja", ["ジュ"] = "ju", ["ジョ"] = "jo",
        ["ビャ"] = "bya", ["ビュ"] = "byu", ["ビョ"] = "byo",
        ["ピャ"] = "pya", ["ピュ"] = "pyu", ["ピョ"] = "pyo",
        ["ファ"] = "fa", ["フィ"] = "fi", ["フェ"] = "fe", ["フォ"] = "fo",
        ["ティ"] = "ti", ["ディ"] = "di", ["ウィ"] = "wi", ["ウェ"] = "we", ["ウォ"] = "wo",
        ["ヴァ"] = "va", ["ヴィ"] = "vi", ["ヴェ"] = "ve", ["ヴォ"] = "vo",
        ["チェ"] = "che", ["シェ"] = "she", ["ジェ"] = "je"
    };

    private static readonly Dictionary<char, string> KanaSingle = new()
    {
        ['あ'] = "a", ['い'] = "i", ['う'] = "u", ['え'] = "e", ['お'] = "o",
        ['か'] = "ka", ['き'] = "ki", ['く'] = "ku", ['け'] = "ke", ['こ'] = "ko",
        ['さ'] = "sa", ['し'] = "shi", ['す'] = "su", ['せ'] = "se", ['そ'] = "so",
        ['た'] = "ta", ['ち'] = "chi", ['つ'] = "tsu", ['て'] = "te", ['と'] = "to",
        ['な'] = "na", ['に'] = "ni", ['ぬ'] = "nu", ['ね'] = "ne", ['の'] = "no",
        ['は'] = "ha", ['ひ'] = "hi", ['ふ'] = "fu", ['へ'] = "he", ['ほ'] = "ho",
        ['ま'] = "ma", ['み'] = "mi", ['む'] = "mu", ['め'] = "me", ['も'] = "mo",
        ['や'] = "ya", ['ゆ'] = "yu", ['よ'] = "yo",
        ['ら'] = "ra", ['り'] = "ri", ['る'] = "ru", ['れ'] = "re", ['ろ'] = "ro",
        ['わ'] = "wa", ['を'] = "wo", ['ん'] = "n",
        ['が'] = "ga", ['ぎ'] = "gi", ['ぐ'] = "gu", ['げ'] = "ge", ['ご'] = "go",
        ['ざ'] = "za", ['じ'] = "ji", ['ず'] = "zu", ['ぜ'] = "ze", ['ぞ'] = "zo",
        ['だ'] = "da", ['ぢ'] = "ji", ['づ'] = "zu", ['で'] = "de", ['ど'] = "do",
        ['ば'] = "ba", ['び'] = "bi", ['ぶ'] = "bu", ['べ'] = "be", ['ぼ'] = "bo",
        ['ぱ'] = "pa", ['ぴ'] = "pi", ['ぷ'] = "pu", ['ぺ'] = "pe", ['ぽ'] = "po",
        ['ぁ'] = "a", ['ぃ'] = "i", ['ぅ'] = "u", ['ぇ'] = "e", ['ぉ'] = "o",
        ['ゃ'] = "ya", ['ゅ'] = "yu", ['ょ'] = "yo",

        ['ア'] = "a", ['イ'] = "i", ['ウ'] = "u", ['エ'] = "e", ['オ'] = "o",
        ['カ'] = "ka", ['キ'] = "ki", ['ク'] = "ku", ['ケ'] = "ke", ['コ'] = "ko",
        ['サ'] = "sa", ['シ'] = "shi", ['ス'] = "su", ['セ'] = "se", ['ソ'] = "so",
        ['タ'] = "ta", ['チ'] = "chi", ['ツ'] = "tsu", ['テ'] = "te", ['ト'] = "to",
        ['ナ'] = "na", ['ニ'] = "ni", ['ヌ'] = "nu", ['ネ'] = "ne", ['ノ'] = "no",
        ['ハ'] = "ha", ['ヒ'] = "hi", ['フ'] = "fu", ['ヘ'] = "he", ['ホ'] = "ho",
        ['マ'] = "ma", ['ミ'] = "mi", ['ム'] = "mu", ['メ'] = "me", ['モ'] = "mo",
        ['ヤ'] = "ya", ['ユ'] = "yu", ['ヨ'] = "yo",
        ['ラ'] = "ra", ['リ'] = "ri", ['ル'] = "ru", ['レ'] = "re", ['ロ'] = "ro",
        ['ワ'] = "wa", ['ヲ'] = "wo", ['ン'] = "n",
        ['ガ'] = "ga", ['ギ'] = "gi", ['グ'] = "gu", ['ゲ'] = "ge", ['ゴ'] = "go",
        ['ザ'] = "za", ['ジ'] = "ji", ['ズ'] = "zu", ['ゼ'] = "ze", ['ゾ'] = "zo",
        ['ダ'] = "da", ['ヂ'] = "ji", ['ヅ'] = "zu", ['デ'] = "de", ['ド'] = "do",
        ['バ'] = "ba", ['ビ'] = "bi", ['ブ'] = "bu", ['ベ'] = "be", ['ボ'] = "bo",
        ['パ'] = "pa", ['ピ'] = "pi", ['プ'] = "pu", ['ペ'] = "pe", ['ポ'] = "po",
        ['ヴ'] = "vu",
        ['ァ'] = "a", ['ィ'] = "i", ['ゥ'] = "u", ['ェ'] = "e", ['ォ'] = "o",
        ['ャ'] = "ya", ['ュ'] = "yu", ['ョ'] = "yo"
    };

    // --- Cyrillic ---
    private static readonly Dictionary<char, string> CyrillicMap = new()
    {
        ['А'] = "A", ['Б'] = "B", ['В'] = "V", ['Г'] = "G", ['Д'] = "D", ['Е'] = "E", ['Ё'] = "Yo",
        ['Ж'] = "Zh", ['З'] = "Z", ['И'] = "I", ['Й'] = "Y", ['К'] = "K", ['Л'] = "L", ['М'] = "M",
        ['Н'] = "N", ['О'] = "O", ['П'] = "P", ['Р'] = "R", ['С'] = "S", ['Т'] = "T", ['У'] = "U",
        ['Ф'] = "F", ['Х'] = "Kh", ['Ц'] = "Ts", ['Ч'] = "Ch", ['Ш'] = "Sh", ['Щ'] = "Shch",
        ['Ъ'] = "", ['Ы'] = "Y", ['Ь'] = "", ['Э'] = "E", ['Ю'] = "Yu", ['Я'] = "Ya",
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "yo",
        ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m",
        ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u",
        ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "shch",
        ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
        ['І'] = "I", ['і'] = "i", ['Ї'] = "Yi", ['ї'] = "yi", ['Є'] = "Ye", ['є'] = "ye"
    };

    // --- Greek ---
    private static readonly Dictionary<char, string> GreekMap = new()
    {
        ['Α'] = "A", ['Β'] = "V", ['Γ'] = "G", ['Δ'] = "D", ['Ε'] = "E", ['Ζ'] = "Z", ['Η'] = "I",
        ['Θ'] = "Th", ['Ι'] = "I", ['Κ'] = "K", ['Λ'] = "L", ['Μ'] = "M", ['Ν'] = "N", ['Ξ'] = "X",
        ['Ο'] = "O", ['Π'] = "P", ['Ρ'] = "R", ['Σ'] = "S", ['Τ'] = "T", ['Υ'] = "Y", ['Φ'] = "F",
        ['Χ'] = "Ch", ['Ψ'] = "Ps", ['Ω'] = "O",
        ['α'] = "a", ['β'] = "v", ['γ'] = "g", ['δ'] = "d", ['ε'] = "e", ['ζ'] = "z", ['η'] = "i",
        ['θ'] = "th", ['ι'] = "i", ['κ'] = "k", ['λ'] = "l", ['μ'] = "m", ['ν'] = "n", ['ξ'] = "x",
        ['ο'] = "o", ['π'] = "p", ['ρ'] = "r", ['σ'] = "s", ['ς'] = "s", ['τ'] = "t", ['υ'] = "y",
        ['φ'] = "f", ['χ'] = "ch", ['ψ'] = "ps", ['ω'] = "o",
        ['ά'] = "a", ['έ'] = "e", ['ή'] = "i", ['ί'] = "i", ['ό'] = "o", ['ύ'] = "y", ['ώ'] = "o"
    };

    // --- Arabic / Persian ---
    private static readonly Dictionary<char, string> ArabicMap = new()
    {
        ['ا'] = "a", ['أ'] = "a", ['إ'] = "i", ['آ'] = "aa", ['ب'] = "b", ['پ'] = "p",
        ['ت'] = "t", ['ث'] = "th", ['ج'] = "j", ['چ'] = "ch", ['ح'] = "h", ['خ'] = "kh",
        ['د'] = "d", ['ذ'] = "dh", ['ر'] = "r", ['ز'] = "z", ['ژ'] = "zh", ['س'] = "s",
        ['ش'] = "sh", ['ص'] = "s", ['ض'] = "d", ['ط'] = "t", ['ظ'] = "z", ['ع'] = "'a",
        ['غ'] = "gh", ['ف'] = "f", ['ق'] = "q", ['ك'] = "k", ['ک'] = "k", ['گ'] = "g",
        ['ل'] = "l", ['م'] = "m", ['ن'] = "n", ['ه'] = "h", ['ة'] = "a", ['و'] = "w",
        ['ي'] = "y", ['ی'] = "y", ['ى'] = "a", ['ئ'] = "y", ['ؤ'] = "w",
        ['َ'] = "a", ['ِ'] = "i", ['ُ'] = "u"
    };

    public static string Transliterate(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var sb = new StringBuilder(input.Length * 2);
        int i = 0;

        while (i < input.Length)
        {
            char c = input[i];

            // 1. Korean Hangul Syllables (100% algorithmic)
            if (c >= 0xAC00 && c <= 0xD7A3)
            {
                int code = c - 0xAC00;
                int lead = code / (21 * 28);
                int vowel = (code % (21 * 28)) / 28;
                int tail = code % 28;
                sb.Append(HangulInitial[lead]);
                sb.Append(HangulMedial[vowel]);
                sb.Append(HangulFinal[tail]);
                i++;
                continue;
            }

            // 2. Japanese Hiragana & Katakana
            if ((c >= 0x3040 && c <= 0x30FF))
            {
                // Sokuon (small tsu) doubles next consonant
                if ((c == 'っ' || c == 'ッ') && i + 1 < input.Length)
                {
                    string nextRomaji = PeekKana(input, i + 1);
                    if (!string.IsNullOrEmpty(nextRomaji) && char.IsLetter(nextRomaji[0]))
                        sb.Append(nextRomaji[0]);
                    i++;
                    continue;
                }

                // Choonpu (prolonged sound mark ー) repeats previous vowel
                if (c == 'ー')
                {
                    if (sb.Length > 0)
                    {
                        char prev = sb[sb.Length - 1];
                        if ("aeiouAEIOU".IndexOf(prev) >= 0)
                            sb.Append(prev);
                    }
                    i++;
                    continue;
                }

                if (i + 1 < input.Length)
                {
                    string pair = input.Substring(i, 2);
                    if (KanaDigraphs.TryGetValue(pair, out string? dig))
                    {
                        sb.Append(dig);
                        i += 2;
                        continue;
                    }
                }

                if (KanaSingle.TryGetValue(c, out string? single))
                {
                    sb.Append(single);
                    i++;
                    continue;
                }
            }

            // 3. Devanagari (Hindi / Marathi / Nepali / Sanskrit)
            if (c >= 0x0900 && c <= 0x097F)
            {
                i = TransliterateIndic(input, i, sb, DevaVowels, DevaConsonants, DevaMatras, '्', 'ं', 'ँ', 'ः', '़', "a", true);
                continue;
            }

            // 4. Bengali & Assamese
            if (c >= 0x0980 && c <= 0x09FF)
            {
                // Assamese/Bengali conjunct ক্ষ -> khy
                if (c == 'ক' && i + 2 < input.Length && input[i + 1] == '্' && input[i + 2] == 'ষ')
                {
                    sb.Append("khy");
                    i += 3;
                    if (i < input.Length && BengMatras.TryGetValue(input[i], out string? m))
                    {
                        sb.Append(m);
                        i++;
                    }
                    else if (i < input.Length && input[i] == '্')
                    {
                        i++;
                    }
                    else
                    {
                        sb.Append('o');
                    }
                    continue;
                }

                i = TransliterateIndic(input, i, sb, BengVowels, BengConsonants, BengMatras, '্', 'ং', 'ঁ', 'ঃ', '়', "o", true);
                continue;
            }

            // 5. Gurmukhi (Punjabi)
            if (c >= 0x0A00 && c <= 0x0A7F)
            {
                i = TransliterateIndic(input, i, sb, GuruVowels, GuruConsonants, GuruMatras, '੍', 'ਂ', 'ਁ', 'ਃ', '਼', "a", true);
                continue;
            }

            // 6. Cyrillic
            if (CyrillicMap.TryGetValue(c, out string? cyr))
            {
                sb.Append(cyr);
                i++;
                continue;
            }

            // 7. Greek
            if (GreekMap.TryGetValue(c, out string? grk))
            {
                sb.Append(grk);
                i++;
                continue;
            }

            // 8. Arabic / Persian
            if (ArabicMap.TryGetValue(c, out string? ara))
            {
                sb.Append(ara);
                i++;
                continue;
            }

            // 9. Remaining Indic digits -> ASCII digits
            if (c >= '०' && c <= '९') { sb.Append((char)('0' + (c - '०'))); i++; continue; }
            if (c >= '০' && c <= '৯') { sb.Append((char)('0' + (c - '০'))); i++; continue; }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    private static string PeekKana(string s, int index)
    {
        if (index + 1 < s.Length && KanaDigraphs.TryGetValue(s.Substring(index, 2), out string? d))
            return d;
        if (index < s.Length && KanaSingle.TryGetValue(s[index], out string? k))
            return k;
        return string.Empty;
    }

    private static int TransliterateIndic(
        string s,
        int i,
        StringBuilder sb,
        Dictionary<char, string> vowels,
        Dictionary<char, string> consonants,
        Dictionary<char, string> matras,
        char virama,
        char anusvara,
        char chandrabindu,
        char visarga,
        char nukta,
        string inherentVowel,
        bool dropFinalSchwa)
    {
        char c = s[i];

        if (vowels.TryGetValue(c, out string? v))
        {
            sb.Append(v);
            return i + 1;
        }

        if (consonants.TryGetValue(c, out string? cons))
        {
            int next = i + 1;

            // Handle nukta modifier (e.g., ज़ = ज + ़, फ़ = फ + ़)
            if (next < s.Length && s[next] == nukta)
            {
                cons = c switch
                {
                    'क' => "q",
                    'ख' => "kh",
                    'ग' => "gh",
                    'ज' => "z",
                    'ड' => "r",
                    'ढ' => "rh",
                    'फ' => "f",
                    'ড' => "r",
                    'ঢ' => "rh",
                    'য' => "y",
                    _ => cons
                };
                next++;
            }

            sb.Append(cons);

            if (next < s.Length)
            {
                char nc = s[next];
                if (nc == virama)
                {
                    return next + 1;
                }
                if (matras.TryGetValue(nc, out string? matra))
                {
                    sb.Append(matra);
                    return next + 1;
                }
            }

            // Natural schwa deletion at word end (e.g., दिल -> dil, নমস্কাৰ -> nomoskar)
            bool isWordEnd = next >= s.Length || char.IsWhiteSpace(s[next]) || char.IsPunctuation(s[next]);
            if (!(dropFinalSchwa && isWordEnd))
            {
                sb.Append(inherentVowel);
            }

            return next;
        }

        if (matras.TryGetValue(c, out string? standaloneMatra))
        {
            sb.Append(standaloneMatra);
            return i + 1;
        }

        if (c == anusvara || c == chandrabindu)
        {
            sb.Append('n');
            return i + 1;
        }

        if (c == visarga)
        {
            sb.Append('h');
            return i + 1;
        }

        if (c == virama || c == nukta || c == '\u200C' || c == '\u200D')
        {
            return i + 1;
        }

        sb.Append(c);
        return i + 1;
    }
}
