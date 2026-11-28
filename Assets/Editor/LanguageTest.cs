using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Checks the translations without playing: every language has every interface line (Resources/Idiomas), with
    /// the same {0} {1} blanks, the same "E - " prompts and the same formatting tags; every line the code asks for
    /// exists; each Historia_&lt;code&gt;.json has the same entries as Historia.json; each language has its credits;
    /// and the game's two fonts can draw every letter used (ã, ç, œ, ...).
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.LanguageTest.Run -quit
    /// </summary>
    public static class LanguageTest
    {
        static readonly List<string> Failures = new List<string>();
        static int passed;

        static void Check(bool ok, string what)
        {
            if (ok) passed++;
            else Failures.Add(what);
            Debug.Log($"[LanguageTest] {(ok ? "PASS" : "FAIL")} {what}");
        }

        [MenuItem("TheLastNight/Prueba de idiomas")]
        public static void Run()
        {
            Failures.Clear();
            passed = 0;
            var es = Loc.Load("es");
            Check(es.Count > 100, $"el español tiene sus textos ({es.Count})");

            // ---- every line the code asks for
            var used = new HashSet<string>();
            foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(file), @"Loc\.[TF]\(\s*""([A-Za-z0-9_.]+)""\s*[,)]"))
                    used.Add(m.Groups[1].Value);
            foreach (var a in Controls.All.Where(a => a < GameAction.Espacio1)) used.Add("action." + a);
            foreach (ResourceType r in Enum.GetValues(typeof(ResourceType)))
            {
                used.Add("item." + r); used.Add("item.short." + r);
                used.Add("pickup.prompt." + r); used.Add("pickup.got." + r);
            }
            foreach (SanityStage s in Enum.GetValues(typeof(SanityStage))) used.Add("sanity." + s);
            foreach (var k in new[] { "Space", "LeftShift", "RightShift", "LeftCtrl", "RightCtrl", "LeftAlt", "RightAlt", "Tab", "Enter", "Backspace", "UpArrow", "DownArrow", "LeftArrow", "RightArrow" })
                used.Add("key." + k);
            foreach (var k in new[] { "Despacho", "Sotano", "Nino", "Atico", "Reja", "Celda1", "Celda2", "Celda3", "Celda4" }) used.Add("keyname." + k);
            foreach (var k in new[] { "sotano", "cripta", "atico" }) used.Add("area." + k);
            foreach (var q in QualitySettings.names) used.Add("quality." + q);
            var missingInCode = used.Where(k => !es.ContainsKey(k)).ToList();
            Check(missingInCode.Count == 0, $"el código solo pide textos que existen ({used.Count}) {string.Join(", ", missingInCode)}");

            var bodyFont = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
            var titleFont = Resources.Load<Font>("Fuentes/Creepster-Regular");
            var spanishStory = Story("Historia");
            Check(MissingGlyphs(bodyFont, "中ж") == "中ж", "la revisión de letras detecta las que una fuente no tiene");

            foreach (var code in Loc.Codes)
            {
                var t = Loc.Load(code);
                if (code != "es")
                {
                    var missing = es.Keys.Where(k => !t.ContainsKey(k)).ToList();
                    var extra = t.Keys.Where(k => !es.ContainsKey(k)).ToList();
                    Check(missing.Count == 0, $"[{code}] tiene todos los textos {string.Join(", ", missing)}");
                    Check(extra.Count == 0, $"[{code}] no tiene textos de más {string.Join(", ", extra)}");
                    var badBlanks = es.Keys.Where(k => t.ContainsKey(k) && Blanks(es[k]) != Blanks(t[k])).ToList();
                    Check(badBlanks.Count == 0, $"[{code}] los huecos {{0}} coinciden {string.Join(", ", badBlanks)}");
                    var badPrompt = es.Keys.Where(k => t.ContainsKey(k) && es[k].StartsWith("E - ") != t[k].StartsWith("E - ")).ToList();
                    Check(badPrompt.Count == 0, $"[{code}] los avisos «E - » coinciden {string.Join(", ", badPrompt)}");
                    var badTags = es.Keys.Where(k => t.ContainsKey(k) && Tags(es[k]) != Tags(t[k])).ToList();
                    Check(badTags.Count == 0, $"[{code}] las etiquetas <b> <color> coinciden {string.Join(", ", badTags)}");
                }

                var storyAsset = Resources.Load<TextAsset>(code == "es" ? "Historia" : "Historia_" + code);
                Check(storyAsset != null, $"[{code}] tiene su historia");
                var story = storyAsset != null ? JsonUtility.FromJson<StoryFile>(storyAsset.text) : null;
                if (story != null && code != "es")
                {
                    Check(!string.IsNullOrEmpty(story.intro), $"[{code}] la historia tiene introducción");
                    Check(story.amenaza.Length == spanishStory.amenaza.Length, $"[{code}] tiene los {spanishStory.amenaza.Length} avisos de amenaza");
                    Check(Ids(story.entradas) == Ids(spanishStory.entradas), $"[{code}] tiene los mismos recuerdos y documentos");
                    Check(Ids(story.finales) == Ids(spanishStory.finales), $"[{code}] tiene los mismos finales");
                    Check(story.entradas.Concat(story.finales).All(e => !string.IsNullOrEmpty(e.titulo) && !string.IsNullOrEmpty(e.texto)),
                        $"[{code}] ningún texto de la historia está vacío");
                }
                var credits = Resources.Load<TextAsset>(code == "es" ? "Creditos" : "Creditos_" + code);
                Check(credits != null, $"[{code}] tiene sus créditos");

                // the letters: body text in Special Elite, titles (menu, endings) in Creepster
                var body = string.Concat(t.Values) + (story != null ? story.intro + string.Concat(story.amenaza) +
                           string.Concat(story.entradas.Concat(story.finales).Select(e => e.titulo + e.texto)) : "") + (credits != null ? credits.text : "");
                var titles = "THE LAST NIGHT" + (story != null ? string.Concat(story.finales.Select(e => e.titulo)) : "") + (t.TryGetValue("pause.title", out var p) ? p : "");
                Check(MissingGlyphs(bodyFont, body) == "", $"[{code}] la fuente Special Elite tiene todas las letras {MissingGlyphs(bodyFont, body)}");
                Check(MissingGlyphs(titleFont, titles) == "", $"[{code}] la fuente Creepster tiene las letras de los títulos {MissingGlyphs(titleFont, titles)}");
            }

            Debug.Log($"[LanguageTest] RESULTADO: {(Failures.Count == 0 ? "OK" : "FALLÓ")} — {passed} correctas, {Failures.Count} fallos");
            if (Application.isBatchMode && Failures.Count > 0)
                EditorApplication.Exit(1);
        }

        static StoryFile Story(string name) => JsonUtility.FromJson<StoryFile>(Resources.Load<TextAsset>(name).text);
        static string Ids(StoryEntry[] e) => string.Join(",", e.Select(x => x.id + ":" + x.tipo));
        static string Blanks(string s) => string.Join(",", Regex.Matches(s, @"\{\d+\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
        static string Tags(string s) => string.Join(",", Regex.Matches(s, @"</?(b|i|color)[^>]*>").Cast<Match>().Select(m => m.Value).OrderBy(x => x));

        /// <summary>
        /// The letters of <paramref name="text"/> the font file has no glyph for. Unity's Font.HasCharacter can't
        /// tell (a dynamic font answers yes and borrows a system font), so this reads the .ttf's own character map.
        /// </summary>
        static string MissingGlyphs(Font font, string text)
        {
            if (font == null)
                return "(sin fuente)";
            var map = CharMap(AssetDatabase.GetAssetPath(font));
            text = Regex.Replace(text, "<[^>]+>", "");
            var chars = text.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).Distinct();
            return new string(chars.Where(c => !map.Contains(c)).ToArray());
        }

        static readonly Dictionary<string, HashSet<int>> Maps = new Dictionary<string, HashSet<int>>();

        /// <summary>Every code point a TrueType/OpenType file maps (cmap subtables of format 4 and 12).</summary>
        static HashSet<int> CharMap(string path)
        {
            if (Maps.TryGetValue(path, out var known))
                return known;
            var set = new HashSet<int>();
            var b = File.ReadAllBytes(path);
            int U16(int o) => (b[o] << 8) | b[o + 1];
            long U32(int o) => ((long)b[o] << 24) | ((long)b[o + 1] << 16) | ((long)b[o + 2] << 8) | b[o + 3];
            int tables = U16(4), cmap = -1;
            for (int i = 0; i < tables; i++)
            {
                int rec = 12 + i * 16;
                if (b[rec] == 'c' && b[rec + 1] == 'm' && b[rec + 2] == 'a' && b[rec + 3] == 'p')
                    cmap = (int)U32(rec + 8);
            }
            if (cmap < 0)
                return set;
            int subtables = U16(cmap + 2);
            for (int i = 0; i < subtables; i++)
            {
                int st = cmap + (int)U32(cmap + 4 + i * 8 + 4);
                int format = U16(st);
                if (format == 4)
                {
                    int segs = U16(st + 6) / 2;
                    int ends = st + 14, starts = ends + segs * 2 + 2, deltas = starts + segs * 2, offsets = deltas + segs * 2;
                    for (int s = 0; s < segs; s++)
                    {
                        int end = U16(ends + s * 2), start = U16(starts + s * 2), delta = U16(deltas + s * 2), ro = U16(offsets + s * 2);
                        for (int c = start; c <= end && c != 0xFFFF; c++)
                        {
                            int glyph;
                            if (ro == 0)
                                glyph = (c + delta) & 0xFFFF;
                            else
                            {
                                int g = offsets + s * 2 + ro + (c - start) * 2;
                                glyph = U16(g);
                                if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                            }
                            if (glyph != 0) set.Add(c);
                        }
                    }
                }
                else if (format == 12)
                {
                    long groups = U32(st + 12);
                    for (int g = 0; g < groups; g++)
                    {
                        int o = st + 16 + g * 12;
                        for (long c = U32(o); c <= U32(o + 4); c++) set.Add((int)c);
                    }
                }
            }
            Maps[path] = set;
            return set;
        }
    }
}
