using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// The promotional trailer's footage: camera moves through the mansion rendered frame by frame (1920x1080,
    /// 30 fps, JPG) with the player's flashlight, doors opening and slamming, failing bulbs — and never the creature
    /// (no spoilers: every copy of it is hidden). Also writes the game's sounds as WAV for the edit.
    /// The edit itself (titles, cuts, sound) is Tools/Blender/trailer_edit.py.
    ///   -executeMethod TheLastNight.EditorTools.Trailer.Render -outDir dir [-preview]
    ///   (-preview: one frame from the middle of each shot, to check the framing)
    /// </summary>
    public static class Trailer
    {
        const int Fps = 30, W = 1920, H = 1080;

        /// <summary>A shot: its name, length in seconds, and what happens at 0..1 of it.</summary>
        sealed class Shot
        {
            public string name;
            public float seconds;
            public Action<float> pose;   // place the camera (and animate the scene) at t = 0..1
        }

        static Camera cam;
        static Light flashlight;
        static float lampBase;

        public static void Render()
        {
            string dir = Arg("-outDir") ?? "Temp/Trailer";
            bool preview = Environment.GetCommandLineArgs().Contains("-preview");
            cam = CoverArt.MakeCamera();   // opens the scene with the cover lighting
            var monster = GameObject.Find("Monstruo");
            if (monster != null) monster.SetActive(false);
            foreach (var m in Object.FindObjectsByType<CctvMonster>(FindObjectsInactive.Include))
                m.gameObject.SetActive(false);
            var lamp = GameObject.Find("Linterna").GetComponent<Light>();
            flashlight = Object.Instantiate(lamp.gameObject, cam.transform).GetComponent<Light>();
            flashlight.transform.localPosition = new Vector3(0.15f, -0.1f, 0f);
            flashlight.transform.localRotation = Quaternion.identity;
            lampBase = flashlight.intensity;

            var shots = Shots();
            var rt = new RenderTexture(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            foreach (var shot in shots)
            {
                string shotDir = Path.Combine(dir, shot.name);
                Directory.CreateDirectory(shotDir);
                int frames = Mathf.RoundToInt(shot.seconds * Fps);
                for (int f = 0; f < frames; f++)
                {
                    if (preview && f != frames / 2)
                        continue;
                    shot.pose(f / (float)Mathf.Max(1, frames - 1));
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(shotDir, preview ? shot.name + ".jpg" : $"{f:0000}.jpg"), tex.EncodeToJPG(92));
                }
                Debug.Log($"[Trailer] {shot.name}: {(preview ? 1 : frames)} cuadros");
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            if (!preview)
                ExportSounds(Path.Combine(dir, "audio"));
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------------ the shots
        static List<Shot> Shots()
        {
            var shots = new List<Shot>();
            var doors = Object.FindObjectsByType<Door>(FindObjectsInactive.Include);

            // 1. the mansion from the gate, slowly closer
            shots.Add(new Shot
            {
                name = "1_jardin", seconds = 5f,
                pose = t => Look(Vector3.Lerp(new Vector3(20f, 1.8f, -47f), new Vector3(20f, 1.75f, -39f), Ease(t)),
                                 new Vector3(20f, 5.2f, 0f), 42f, false, t),
            });

            // 2. the front door opens on the hall
            var front = doors.OrderBy(d => Vector3.Distance(d.transform.position, new Vector3(20f, 0f, 0f)))
                             .First(d => !d.isExit);
            var frontShut = front.transform.rotation;
            float frontSign = OpenSign(front, new Vector3(20f, 1f, 3f));   // swings into the house
            shots.Add(new Shot
            {
                name = "2_puerta", seconds = 4.5f,
                pose = t =>
                {
                    float open = Ease(Mathf.InverseLerp(0.15f, 0.8f, t));
                    front.transform.rotation = Quaternion.AngleAxis(frontSign * 95f * open, Vector3.up) * frontShut;
                    Look(Vector3.Lerp(new Vector3(20.3f, 1.6f, -3.4f), new Vector3(20.2f, 1.6f, -2.0f), t),
                         new Vector3(20f, 1.5f, 2f), 60f, true, t);
                },
            });

            // 3. up the grand staircase
            shots.Add(new Shot
            {
                name = "3_escalera", seconds = 5f,
                pose = t =>
                {
                    front.transform.rotation = Quaternion.AngleAxis(frontSign * 95f, Vector3.up) * frontShut;
                    float z = Mathf.Lerp(1.2f, 7.6f, t);
                    float floor = Mathf.Clamp01((z - 2.4f) / 6.2f) * 3.9f;
                    Look(new Vector3(20.5f, 1.65f + floor, z), new Vector3(20.5f, 2.2f + floor + 1.2f, z + 4f), 62f, true, t, bob: true);
                },
            });

            // 4. the photo of the family, glowing
            var photo = GameObject.Find("Objeto__foto").transform.position;
            Vector3 away = Quaternion.Euler(0f, 40f, 0f) * Flat(new Vector3(20f, photo.y, 13f) - photo).normalized;
            float eyeY = Mathf.Floor(photo.y / 3.9f + 0.05f) * 3.9f + 1.5f;
            var glow = new GameObject("BrilloTrailer").AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.45f, 0.65f, 1f);
            glow.range = 1.4f;
            glow.transform.position = photo + Vector3.up * 0.15f;
            glow.enabled = false;
            shots.Add(new Shot
            {
                name = "4_recuerdo", seconds = 4f,
                pose = t =>
                {
                    glow.enabled = true;
                    glow.intensity = 0.7f + 0.25f * Mathf.Sin(t * 9f);
                    Vector3 eye = photo + away * Mathf.Lerp(1.7f, 0.95f, Ease(t));
                    eye.y = Mathf.Lerp(eyeY, eyeY - 0.25f, t);
                    Look(eye, photo, 55f, true, t);
                },
            });

            // 5. the library, a bulb failing
            var libLight = NearestLight(new Vector3(32f, 2.5f, 5f));
            float libBase = libLight != null ? libLight.intensity : 0f;
            shots.Add(new Shot
            {
                name = "5_biblioteca", seconds = 4f,
                pose = t =>
                {
                    glow.enabled = false;
                    if (libLight != null)
                        libLight.intensity = libBase * Flicker(t * 4f, 3f);
                    Vector3 look = Vector3.Lerp(new Vector3(36f, 1.0f, 2f), new Vector3(35f, 1.3f, 8.5f), Ease(t));
                    Look(new Vector3(26.2f, 1.6f, 9.2f), look, 62f, true, t);
                },
            });

            // 6. under a bed, looking out at the room
            var bed = Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include).Where(h => h.underBed)
                            .OrderBy(h => h.transform.position.y).ThenBy(h => h.name).FirstOrDefault();
            if (bed != null)
            {
                Vector3 eye0 = bed.EyePosition;
                Vector3 outDir = Flat(bed.exitPoint.position - eye0).normalized;
                shots.Add(new Shot
                {
                    name = "6_bajo_la_cama", seconds = 3.5f,
                    pose = t =>
                    {
                        if (libLight != null) libLight.intensity = libBase;
                        Vector3 side = Vector3.Cross(Vector3.up, outDir) * Mathf.Lerp(-0.12f, 0.12f, t);
                        Look(eye0 + side, eye0 + outDir * 4f + Vector3.up * 0.35f, 70f, true, t, lamp: 0.25f);
                    },
                });
            }

            // 7. a door slams shut by itself
            var slam = doors.Where(d => string.IsNullOrEmpty(d.keyId) && !d.isExit && d.name.Contains("PB")
                                        && d.transform.position.z > 12.4f && d.transform.position.z < 13.6f
                                        && d.transform.position.x > 24f && d.transform.position.x < 35f)
                            .OrderBy(d => d.transform.position.x).FirstOrDefault();
            if (slam != null)
            {
                var slamShut = slam.transform.rotation;
                Vector3 hinge = slam.transform.position;
                Vector3 eye = hinge + new Vector3(-3.6f, 1.6f, -1.6f);
                float slamSign = OpenSign(slam, hinge + new Vector3(0f, 1f, 2f));
                shots.Add(new Shot
                {
                    name = "7_portazo", seconds = 3f,
                    pose = t =>
                    {
                        float shut = Mathf.InverseLerp(0.5f, 0.6f, t);   // wide open, then all at once
                        slam.transform.rotation = Quaternion.AngleAxis(slamSign * 92f * (1f - shut * shut), Vector3.up) * slamShut;
                        float shake = t > 0.6f ? Mathf.Exp(-(t - 0.6f) * 12f) * 0.03f : 0f;
                        Look(eye + UnityEngine.Random.insideUnitSphere * shake, hinge + new Vector3(0.5f, 1.2f, 0.3f), 60f, true, t);
                    },
                });
            }

            // 8. the upstairs corridor; the flashlight stutters and dies
            shots.Add(new Shot
            {
                name = "8_pasillo", seconds = 3.5f,
                pose = t =>
                {
                    float die = t < 0.45f ? 1f : t < 0.85f ? Flicker(t * 6f, 9f) : 0f;
                    Look(Vector3.Lerp(new Vector3(3f, 5.5f, 11.5f), new Vector3(6.5f, 5.5f, 11.5f), t),
                         new Vector3(38f, 5.2f, 11.6f), 58f, true, t, bob: true, lamp: die);
                },
            });
            return shots;
        }

        // ------------------------------------------------------------------ helpers
        static void Look(Vector3 eye, Vector3 at, float fov, bool lampOn, float t, bool bob = false, float lamp = 1f)
        {
            if (bob)   // the walk: a gentle head bob
                eye += new Vector3(Mathf.Cos(t * 18f) * 0.015f, Mathf.Sin(t * 36f) * 0.02f, 0f);
            cam.transform.position = eye;
            cam.transform.LookAt(at);
            // breathing: the hand holding the light is never perfectly still
            cam.transform.rotation *= Quaternion.Euler(Mathf.Sin(t * 7f) * 0.4f, Mathf.Sin(t * 5f + 1f) * 0.5f, 0f);
            cam.fieldOfView = fov;
            flashlight.enabled = lampOn && lamp > 0.01f;
            flashlight.intensity = lampBase * lamp;
        }

        static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>A failing bulb: mostly on, dips and short blackouts.</summary>
        static float Flicker(float x, float seed)
        {
            float n = Mathf.PerlinNoise(seed, x * 6f);
            return n < 0.3f ? 0f : Mathf.Lerp(0.35f, 1f, n);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Which way (+1/-1) a door swings to move its leaf towards <paramref name="towards"/>.</summary>
        static float OpenSign(Door door, Vector3 towards)
        {
            var leaf = door.GetComponentInChildren<Renderer>();
            Vector3 centre = leaf != null ? leaf.bounds.center : door.transform.position + door.transform.right;
            Vector3 arm = Flat(centre - door.transform.position);
            Vector3 plus = Quaternion.AngleAxis(90f, Vector3.up) * arm;
            return Vector3.Dot(plus, Flat(towards - door.transform.position)) >= 0f ? 1f : -1f;
        }

        static Light NearestLight(Vector3 p) =>
            Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)
                  .Where(l => l.type == LightType.Point && l.range > 3f)
                  .OrderBy(l => Vector3.Distance(l.transform.position, p)).FirstOrDefault();

        // ------------------------------------------------------------------ sound
        /// <summary>The game's own sounds for the edit: recordings from Resources/Sonidos, the rest generated.</summary>
        static void ExportSounds(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (var s in new[] { Sound.CajaMusical, Sound.Ambiente, Sound.Latido, Sound.Susurro, Sound.Golpe,
                                      Sound.Susto, Sound.Grito, Sound.Estatica, Sound.Rechinido, Sound.Tecla })
                WriteWav(ProceduralAudio.Create(s), Path.Combine(dir, s + ".wav"));
            foreach (var f in new[] { "PuertaAbrir", "PuertaCerrar", "Portazo" })
                File.Copy($"Assets/Resources/Sonidos/{f}.wav", Path.Combine(dir, f + ".wav"), true);
            Debug.Log("[Trailer] sonidos → " + dir);
        }

        static void WriteWav(AudioClip clip, string file)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            using var w = new BinaryWriter(File.Create(file));
            int bytes = data.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)clip.channels);
            w.Write(clip.frequency); w.Write(clip.frequency * clip.channels * 2); w.Write((short)(clip.channels * 2)); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (var v in data)
                w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
