"""Rebuild local derived textures from the user's licensed inputs."""
import tempfile
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageFilter
import shutil

def read_channel(filename, channel, size):
    with Image.open(ASSETS / filename) as source:
        plane = source.getchannel(channel).resize((size, size), Image.Resampling.LANCZOS)
    return np.asarray(plane, np.float32) / 255


def saturate(values):
    return np.clip(values, 0., 1.)


def quantize(values):
    return np.rint(255 * saturate(values)).astype(np.uint8)


def blur(a, sigma):
    return cv2.GaussianBlur(a, (0, 0), sigma)


def normalized_occlusion(part, size):
    ao = read_channel(f"{part}_occlusionmap_preset.png", "G", size)
    coverage = (ao > .025).astype(np.float32)
    radius = size / 250
    weight = blur(coverage, radius)
    # Never let the unused black space beyond an island darken a UV seam.
    avg = np.divide(blur(ao * coverage, radius), weight, out=np.ones_like(ao), where=weight > .01)
    return saturate((.976 - avg) / .47)


def body_fields(size):
    # Control points use the AX body UV atlas in 480-unit coordinates.
    y, x = np.ogrid[:size, :size]
    x = (x.astype(np.float32) + .5) * (480 / size)
    y = (y.astype(np.float32) + .5) * (480 / size)
    shine = np.zeros((size, size), np.float32)
    core = np.zeros_like(shine)
    form = np.zeros_like(shine)
    joints = np.zeros_like(shine)

    def ellipse(target, cx, cy, sx, sy, power, slope=0):
        # Evaluate only the local footprint of each elliptical lobe.
        start_x = max(0, int((cx - 3.7 * (sx + abs(slope) * sy)) * size / 480))
        end_x = min(size, int((cx + 3.7 * (sx + abs(slope) * sy)) * size / 480) + 1)
        start_y = max(0, int((cy - 3.7 * sy) * size / 480))
        end_y = min(size, int((cy + 3.7 * sy) * size / 480) + 1)
        ys = y[start_y:end_y] - cy
        xs = x[:, start_x:end_x] - cx - slope * ys
        amount = power * np.exp(-.5 * ((xs / sx) ** 2 + (ys / sy) ** 2))
        region = target[start_y:end_y, start_x:end_x]
        np.maximum(region, amount, out=region)

    for side in (-1, 1):
        # Thighs, knee caps, shins and calves. Front and back use different islands.
        front = 75 + 37 * side
        back = 214.5 + 33 * side
        ellipse(shine, front + 1.5 * side, 242, 13, 34, 1., -.035 * side)
        ellipse(core, front + 3 * side, 231, 2.35, 17, .96, -.057 * side)
        ellipse(core, front + 5 * side, 213, 1.65, 4, .80, -.07 * side)
        ellipse(core, front + 1.3 * side, 269, 1.7, 6, .67, -.067 * side)
        ellipse(shine, front, 307, 8.2, 9, .98)
        ellipse(core, front + side * 1.7, 305, 2.4, 2.65, .97)
        ellipse(core, front - side * 2.6, 301.5, .95, 1., .79)
        ellipse(joints, front, 310, 14, 12, .68)
        ellipse(shine, front - side, 356, 9.5, 32, .90, -.011 * side)
        ellipse(core, front + side * 1.1, 355, 1.63, 19, .94, -.034 * side)
        ellipse(core, front + side * 2.8, 329, 1.7, 5, .65, -.06 * side)
        ellipse(shine, back, 249, 13, 32, .68)
        ellipse(shine, back, 350, 11, 22, .90, .024 * side)
        ellipse(core, back + side, 349, 2.6, 13, .73, .035 * side)
        ellipse(core, back + side * 3, 250, 2.7, 19, .59, -.057 * side)
        ellipse(form, back, 307, 11, 11, .60)
        ellipse(joints, back, 307, 16, 15, 1.)
        ellipse(shine, front, 427, 9, 11, .52)
        # Upper back, shoulder blades and the two sides of the waist.
        ellipse(shine, 214 + side * 23, 56, 12, 19, .77, side * .16)
        ellipse(core, 214 + side * 22, 51, 4.2, 8, .39, side * .23)
        ellipse(shine, 214 + side * 16, 124, 8, 28, .48, -.06 * side)
        ellipse(shine, 75 + side * 18, 111, 8.5, 23, .69, -.13 * side)
        ellipse(form, 75 + side * 28, 125, 6, 22, .54, side * .16)
        ellipse(shine, 75 + side * 21, 39, 12, 6, .89)
        ellipse(core, 75 + side * 18, 36, 8, 1.75, .45)
        ellipse(shine, 75 + side * 39, 167, 13, 14, .64)
        ellipse(shine, 214 + side * 27, 172, 16, 19, .55)
    ellipse(form, 214, 89, 5.8, 37, .74)
    ellipse(form, 75, 135, 5, 12, .55)
    # Arms run horizontally across the atlas in opposing directions.
    for start, center, sign in [(283, 75, 1), (476, 165, -1)]:
        ellipse(shine, start + sign * 21, center - 4, 15, 14, .95)
        ellipse(shine, start + sign * 52, center - 4, 21, 10, .72)
        ellipse(core, start + sign * 38, center - 6, 15, 2.8, .51)
        ellipse(joints, start + sign * 81, center, 8.5, 15, 1.)
        ellipse(shine, start + sign * 113, center - 2, 20, 11, .88)
        ellipse(core, start + sign * 111, center - 4, 13, 2.5, .62)
    return shine, core, form, joints


def material_textures(part, *, output=None, neck_alpha=None):
    output = Path(output)
    size = 2048 if part == "body" else 1024
    occ = normalized_occlusion(part, size)
    blush = read_channel(f"{part}_blush_03_skineffects.png", "A", size)
    if part == "body":
        shine, core, form, joints = body_fields(size)
        drawn = read_channel("body_drawnmap_preset.png", "R", size)
        authored_shade = read_channel("body_drawnmap_preset.png", "G", size)
        form = np.maximum(form, saturate((blur(authored_shade, 8) - .16) * 1.65))
        # Keep a continuous gloss floor. Vary reflection size with curvature.
        gloss = .565 + .271 * shine + .113 * core + .068 * drawn - .137 * occ - .043 * form
        blush *= .96 - .46 * joints
        # Broad, softly shaded form around a narrow pearl reflection.
        legs = np.zeros_like(shine)
        legs[int(.423*size):, :int(.587*size)] = 1.
        legs = blur(legs, size / 40)
        shade = .112 + .115 * occ + .072 * form + .019 * joints - .054 * shine
        shade += legs * (.058 + .086 * shine)
        light = saturate(.068 * shine + (.505 + legs * .416) * core + .085 * drawn)
        grain = .76 + .24 * shine - .19 * occ
    else:
        # Match the neck while allowing the original makeup to read on cheeks.
        gloss = .66 - .13 * occ - .053 * blush
        shade = .068 + .042 * occ
        light = np.zeros_like(occ)
        grain = .87 - .13 * occ
    if neck_alpha is not None:
        # The standard KKS head ends at the bottom edge of its UV. The two
        # upper edges of the torso atlas meet it at the front and back.
        def feather(t):
            t = saturate(t)
            return t * t * (3.0 - 2.0 * t)
        coord = (np.arange(size, dtype=np.float32) + .5) / size
        if part == 'body':
            dist = np.minimum(abs(480*coord-75), abs(480*coord-214))
            weight = feather((27-dist)/5)[None, :] * feather((15.-480*coord)/12.)[:, None]
            shade += weight * (neck_alpha-shade)
            light *= 1.-weight
            gloss += weight * (.575-gloss)
        else:
            weight = feather((coord-.938)/.048)[:, None]
            gloss += weight * (.18-gloss)
    detail = read_channel(f"{part}_microgloss_wet.png", "A", 64)
    detail = np.tile(detail - detail.mean(), (size // 64, size // 64))
    gloss = saturate(gloss + .29 * detail)
    packed = np.full((size, size, 4), 255, np.uint8)
    packed[:, :, 0] = 0
    packed[:, :, 3] = quantize(gloss)
    Image.fromarray(packed).save(output / f"{part}_smoothness.png")
    mask = np.full((size, size, 3), 255, np.uint8)
    mask[:, :, 1] = quantize(grain)
    Image.fromarray(mask).resize((1024, 1024), Image.Resampling.LANCZOS).save(output / f"{part}_grain.png")

    # Composite color, original SkinEffects blush and broad pearl accents in linear RGB.
    base = Image.open(ASSETS / f"{part}_blush_03_skineffects.png").convert("RGB")
    original = np.asarray(base.resize((size, size)), np.float32) / 255
    alpha = shade * (1 - blush) + blush
    final_alpha = alpha * (1 - light) + light
    tint = np.array([.715, .389, .384], np.float32)
    sheen = np.array([1., .984, .964], np.float32)
    for i in range(3):
        rgb = tint[i] ** 2.2 * shade * (1 - blush) + original[:, :, i] ** 2.2 * blush
        rgb = (rgb * (1 - light) + light * sheen[i] ** 2.2) / np.maximum(final_alpha, 1.e-5)
        packed[:, :, i] = quantize(rgb ** (1 / 2.2))
    packed[:, :, 3] = quantize(final_alpha)
    Image.fromarray(packed).save(output / f"{part}_tint.png")



def grain_data():
    tile=root/'body_normalmapdetail_preset.png'
    data=np.asarray(Image.open(tile),np.float32)/255
    h,w=data.shape[:2]
    dx=data[:,:,3]-.5
    dy=-(data[:,:,1]**2.2-.5)
    # Periodic screened Poisson integration. Suppress large scale variations
    # so the tile cannot introduce lighting gradients or visible boundaries.
    kx=2*np.pi*np.fft.fftfreq(w)[None,:]
    ky=2*np.pi*np.fft.fftfreq(h)[:,None]
    k2=kx*kx+ky*ky
    field=-1j*(kx*np.fft.fft2(dx)+ky*np.fft.fft2(dy))/(k2+.34**2)
    z=np.fft.ifft2(field*np.exp(-.18*k2)).real
    z=(z-z.mean())/z.std()
    z=np.clip(z,-2.7,2.3)
    # Az MultiplyAndDouble uses 0.5 gamma as its neutral value.
    values=np.clip(.5+.102*z,.19,.78)
    values*=.5/np.mean(values**2.2)**(1/2.2)
    encoded=np.rint(255*values).astype('uint8')
    target=root/'skin_grain_ag.png'
    if target.exists():
        assert np.array_equal(np.asarray(Image.open(target))[:,:,0],encoded)
    else:
        Image.fromarray(np.repeat(encoded[:,:,None],3,axis=2)).save(target)
    return target


def gloss():
    src = Image.open(root / 'body_normalmapdetail_preset.png').convert('RGBA')
    g = np.asarray(src.getchannel('G'), dtype=np.float32)
    local = np.asarray(src.getchannel('G').filter(ImageFilter.GaussianBlur(3)), dtype=np.float32)
    relief = np.abs(g - local)
    scale = max(float(np.percentile(relief, 95)), 1.0)
    relief = np.clip(relief / scale, 0, 1)

    for name, base, sparkle in [('body_microgloss_ax.png', .40, .43),
                                ('face_microgloss_ax.png', .38, .32)]:
        # Keep the average matte while reserving glossy values for sparse
        # high-frequency islands from the original authored normal texture.
        alpha = np.uint8(np.clip((base + sparkle * relief ** 3) * 255, 0, 255))
        rgba = np.empty((g.shape[0], g.shape[1], 4), dtype=np.uint8)
        rgba[..., 0] = 0
        rgba[..., 1] = 255
        rgba[..., 2] = 255
        rgba[..., 3] = alpha
        Image.fromarray(rgba, 'RGBA').save(root / name)
        print(name, int(alpha.min()), int(np.median(alpha)), int(alpha.max()))
    for part, base, sparkle in [('body', .68, .23), ('face', .56, .21)]:
        source = Image.open(root / f'{part}_normalmapdetail_preset.png').convert('RGBA').getchannel('G')
        green = np.asarray(source, dtype=np.float32)
        smooth = np.asarray(source.filter(ImageFilter.GaussianBlur(3)), dtype=np.float32)
        relief = np.abs(green - smooth)
        relief /= max(float(np.percentile(relief, 95)), 1.0)
        alpha = np.uint8(np.clip(base + sparkle * np.clip(relief, 0, 1) ** 3, 0, 1) * 255)
        rgba = np.empty((*alpha.shape, 4), dtype=np.uint8)
        rgba[..., 0] = 0
        rgba[..., 1:3] = 255
        rgba[..., 3] = alpha
        out = root / f'{part}_microgloss_wet.png'
        Image.fromarray(rgba, 'RGBA').save(out)
        print(out, 'alpha min/median/max', alpha.min(), np.median(alpha), alpha.max())

def generate(folder):
    global root, ASSETS
    folder.mkdir(parents=True,exist_ok=True)
    needed=['body_drawnmap_preset.png']
    for side in ('body','face'):
        needed += [side+'_'+n+'.png' for n in ('normalmapdetail_preset','occlusionmap_preset','blush_03_skineffects')]
    missing=[n for n in needed if not (folder/n).is_file()]
    if missing:
        raise FileNotFoundError('请按资源指南将原图放到 Assets\n'+'\n'.join(missing))
    count=0
    with tempfile.TemporaryDirectory(dir=folder) as temp:
        root=ASSETS=Path(temp)
        for name in needed:
            shutil.copyfile(folder/name,root/name)
        gloss()
        grain_data()
        sub=root/'reflective_doll_wet_sheen_20261213'
        sub.mkdir()
        for side in ('body','face'):
            material_textures(side,output=sub,neck_alpha=.077)
            for kind in ('smoothness','tint'):
                if side=='face' and kind=='tint':
                    continue
                (sub/f'{side}_{kind}.png').rename(sub/f'{side}_{kind}_neck.png')
        for path in root.rglob('*.png'):
            dest=folder/path.relative_to(root)
            if dest.exists() or path.name.endswith('_grain.png'):
                continue
            dest.parent.mkdir(exist_ok=True)
            path.rename(dest)
            count+=1
    return f'已生成 {count} 张衍生图，未覆盖已有文件'
