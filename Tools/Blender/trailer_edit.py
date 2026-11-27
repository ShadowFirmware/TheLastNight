"""The promotional trailer's edit: titles, cuts, fades and sound over the footage rendered by Unity
(TheLastNight.EditorTools.Trailer.Render). No creature on screen — it is only heard, once, at the end.

Usage:
  blender -b --factory-startup --python trailer_edit.py -- <footage_dir> <fonts_dir> <out.mp4>
  <footage_dir> has one folder of JPG frames per shot (1_jardin, 2_puerta, ...) and audio/*.wav
  <fonts_dir>   is Assets/Resources/Fuentes (Creepster for the title, Special Elite for the rest)
1920x1080, 30 fps, H.264 + AAC.
"""
import bpy, os, sys, wave

FOOT, FONTS, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
FPS = 30
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1920, 1080, 100
sc.render.fps = FPS
se = sc.sequence_editor_create()
S = se.strips

BONE = (0.85, 0.82, 0.78, 1.0)
BLOOD = (0.78, 0.13, 0.12, 1.0)
GREY = (0.55, 0.55, 0.55, 1.0)
title_font = bpy.data.fonts.load(os.path.join(FONTS, "Creepster-Regular.ttf"))
body_font = bpy.data.fonts.load(os.path.join(FONTS, "SpecialElite-Regular.ttf"))


def F(seconds):
    return int(round(seconds * FPS)) + 1


def fade(strip, start, end, fin=0.6, fout=0.6, peak=1.0):
    """Keyframe blend_alpha: in over fin seconds, out over fout seconds (0 = a cut)."""
    a, b = F(start), F(end)
    pts = [(a, 0.0 if fin else peak)]
    if fin:
        pts.append((a + int(fin * FPS), peak))
    if fout:
        pts.append((b - int(fout * FPS), peak))
    pts.append((b, 0.0 if fout else peak))
    for frame, value in pts:
        strip.blend_alpha = value
        strip.keyframe_insert("blend_alpha", frame=frame)


STARTS = {}


def shot(name, start, channel=2, fin=0.0, fout=0.0):
    STARTS[name] = start
    d = os.path.join(FOOT, name)
    files = sorted(f for f in os.listdir(d) if f.endswith(".jpg"))
    st = S.new_image(name=name, filepath=os.path.join(d, files[0]), channel=channel, frame_start=F(start))
    for f in files[1:]:
        st.elements.append(f)
    st.blend_type = 'ALPHA_OVER'
    st.color_multiply = 1.2   # a touch brighter than the game: video compression crushes the darks
    end = start + len(files) / FPS
    if fin or fout:
        fade(st, start, end, fin, fout)
    print(f"TRAILER {name}: {start:.1f}-{end:.1f}s")
    return end


def text(body, start, end, size, y, color=BONE, font=None, fin=0.6, fout=0.6, channel=5):
    st = S.new_effect(name=body[:20], type='TEXT', channel=channel, frame_start=F(start), length=F(end) - F(start))
    st.text = body
    st.font = font or body_font
    st.font_size = size
    st.color = color
    st.location = (0.5, y)
    st.alignment_x = 'CENTER'
    st.anchor_x, st.anchor_y = 'CENTER', 'CENTER'
    st.use_shadow = True
    st.shadow_color = (0, 0, 0, 0.9)
    st.wrap_width = 0.9
    st.blend_type = 'ALPHA_OVER'
    fade(st, start, end, fin, fout)
    return st


def sound(name, start, volume, fin=0.0, fout=0.0, length=None, channel=10):
    path = os.path.join(FOOT, "audio", name + ".wav")
    st = S.new_sound(name=name, filepath=path, channel=channel, frame_start=F(start))
    if length is not None:
        st.frame_final_end = min(st.frame_final_end, F(start + length))
    end_frame = st.frame_final_end
    if fin or fout:
        for frame, v in ((F(start), 0.0 if fin else volume), (F(start + fin), volume),
                         (end_frame - int(fout * FPS), volume), (end_frame, 0.0 if fout else volume)):
            st.volume = v
            st.keyframe_insert("volume", frame=frame)
    else:
        st.volume = volume
    return st


def seconds_of(name):
    with wave.open(os.path.join(FOOT, "audio", name + ".wav")) as w:
        return w.getnframes() / w.getframerate()


def loop(name, start, end, volume, channel, fin=1.0, fout=1.0):
    """Lay a sound end to end from start to end (ambience, heartbeat)."""
    n, t, strips = seconds_of(name), start, []
    while t < end - 0.05:
        strips.append(sound(name, t, volume, length=min(n, end - t), channel=channel))
        t += n
    if strips:   # fade the whole bed in and out
        first, last = strips[0], strips[-1]
        first.volume = 0.0; first.keyframe_insert("volume", frame=F(start))
        first.volume = volume; first.keyframe_insert("volume", frame=F(start + fin))
        last.volume = volume; last.keyframe_insert("volume", frame=last.frame_final_end - int(fout * FPS))
        last.volume = 0.0; last.keyframe_insert("volume", frame=last.frame_final_end)
    return strips


# ---------------------------------------------------------------- picture
black = S.new_effect(name="negro", type='COLOR', channel=1, frame_start=1, length=F(56))
black.color = (0, 0, 0)

text("Hace veinte años que no pisas\nla mansión Albarrán.", 0.4, 3.6, 64, 0.5)
end = shot("1_jardin", 3.8, fin=1.0, fout=0.6)
text("«Tomi, ven a casa.\nTe estoy esperando.»", end + 0.2, end + 3.2, 66, 0.5)
t = end + 3.4
t = shot("2_puerta", t, fin=0.4)
t = shot("3_escalera", t, fout=0.5)
text("Encuentra los recuerdos de Lucía.", t + 0.2, t + 2.6, 62, 0.5)
t += 2.8
t = shot("4_recuerdo", t, fin=0.5)
t = shot("5_biblioteca", t, fout=0.5)
text("Algo vive en la casa contigo.", t + 0.2, t + 2.8, 66, 0.5, color=BLOOD)
t += 3.0
scare_start = t
t = shot("6_bajo_la_cama", t, fin=0.4)
slam_start = t
t = shot("7_portazo", t)
t = shot("8_pasillo", t)
dark = t
title = dark + 1.6
text("THE LAST NIGHT", title, title + 8.5, 190, 0.56, font=title_font, fin=1.2, fout=1.0, channel=5)
text("La mansión Albarrán", title + 0.8, title + 8.5, 50, 0.42, color=BLOOD, fin=1.0, fout=1.0, channel=6)
text("DEMO GRATIS", title + 2.6, title + 8.5, 48, 0.29, fin=0.8, fout=1.0, channel=7)
text("shadowfirmware.itch.io/the-last-night", title + 2.9, title + 8.5, 36, 0.23, fin=0.8, fout=1.0, channel=8)
text("Juega con audífonos", title + 3.4, title + 8.5, 28, 0.1, color=GREY, fin=0.8, fout=1.0, channel=9)
END = title + 8.8

# ---------------------------------------------------------------- sound
loop("Ambiente", 0.0, dark + 0.6, 0.35, channel=10, fin=2.0, fout=0.3)
loop("CajaMusical", 0.6, scare_start, 0.5, channel=11, fin=1.5, fout=3.0)   # the lullaby, until something is wrong
sound("PuertaAbrir", STARTS["2_puerta"] + 0.15 * 4.5, 0.9, channel=12)   # the leaf starts moving at 15 %
sound("Susurro", STARTS["4_recuerdo"] + 0.5, 0.45, channel=13)
loop("Latido", scare_start - 2.6, dark + 0.2, 0.75, channel=14, fin=2.5, fout=0.2)
sound("Portazo", slam_start + 0.6 * 3.0, 1.0, channel=15)
sound("Golpe", slam_start + 0.6 * 3.0 + 0.02, 0.6, channel=16)
sound("Estatica", dark - 1.6, 0.25, fin=0.3, fout=0.2, length=1.6, channel=17)
sound("Grito", dark + 0.35, 0.4, fout=0.8, channel=18)            # far away, in the dark: heard, never seen
sound("Susto", title, 0.75, channel=19)
sound("CajaMusical", title + 0.8, 0.35, fin=1.0, fout=2.0, length=END - title - 0.8, channel=20)

# ---------------------------------------------------------------- render
sc.frame_start, sc.frame_end = 1, F(END)
r = sc.render
r.use_sequencer = True
try:
    r.image_settings.media_type = 'VIDEO'
except Exception:
    pass
r.image_settings.file_format = 'FFMPEG'
r.ffmpeg.format = 'MPEG4'
r.ffmpeg.codec = 'H264'
r.ffmpeg.constant_rate_factor = 'HIGH'
r.ffmpeg.ffmpeg_preset = 'GOOD'
r.ffmpeg.audio_codec = 'AAC'
r.ffmpeg.audio_bitrate = 192
r.ffmpeg.audio_channels = 'STEREO'
r.ffmpeg.audio_mixrate = 48000
r.filepath = OUT
print(f"TRAILER total {END:.1f}s, {sc.frame_end} cuadros → {OUT}")
bpy.ops.render.render(animation=True)
print("TRAILER listo")
