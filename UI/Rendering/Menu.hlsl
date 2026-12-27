// 菜单材质。改动后运行同目录的 build.py，重新生成嵌入插件的 menu.bundle。
// 所有通道输出预乘透明度的颜色：rgb 超出 alpha 的部分就是叠加上去的光。

float4 _MainTex_ST;
float4 _Frame;    // 时间（秒，按 1000 循环）、辉光强度、每逻辑单位的像素数、页面进入进度
float4 _Rect;     // 绘制区域的左上角和尺寸（像素）
float4 _Box;      // 主体在绘制区域内的左上角和尺寸（像素）
float4 _Pointer;  // 指针在绘制区域内的位置（像素）、光照强度
float4 _Look;     // 各通道自己的参数，见通道开头的说明
float4 _More;
float4 _Tint;
float4 _Deep;
float4 _Uv;       // 贴图取样区域
float4 _Texel;    // 贴图每像素的纹理坐标

Texture2D _MainTex : register(t0);
SamplerState sampler_MainTex : register(s0);
Texture2D _GUIClipTexture : register(t1);
SamplerState sampler_GUIClipTexture : register(s1);
Texture2D _Noise : register(t2);
SamplerState sampler_Noise : register(s2);
Texture2D _Scene : register(t3);
SamplerState sampler_Scene : register(s3);
Texture2D _Pines : register(t4);
SamplerState sampler_Pines : register(s4);

#define TIME _Frame.x
#define GLOW _Frame.y
#define PX _Frame.z

struct V
{
    float4 position : SV_POSITION;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 clip : TEXCOORD1;
};

float2 local(V i) { return float2(i.uv.x, 1 - i.uv.y) * _Rect.zw; }

float4 finish(V i, float3 light, float alpha)
{
    // 一个灰阶以内的抖动，消除大面积暗部渐变的色带。
    float dither = (_Noise.Load(int3((int2)i.position.xy & 511, 0)).a - 0.5) / 255;
    float visible = i.color.a * _GUIClipTexture.Sample(sampler_GUIClipTexture, i.clip).a;
    return float4(max(light + dither * alpha, 0), saturate(alpha)) * visible;
}

float4 noise(float2 uv) { return _Noise.Sample(sampler_Noise, uv); }

float wave(float rate, float offset) { return sin(6.2831853 * (rate * TIME + offset)); }

float hash(float2 p)
{
    float3 h = frac(p.xyx * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float outside(float2 p, float4 box)
{
    float2 d = abs(p - box.xy - box.zw * .5) - box.zw * .5;
    return length(max(d, 0)) + min(max(d.x, d.y), 0);
}

// 冷铁烧到白热的颜色。
float3 heat(float t)
{
    float3 c = lerp(float3(.20, .022, .045), float3(.66, .075, .15), smoothstep(0, .42, t));
    c = lerp(c, float3(1, .27, .19), smoothstep(.45, .80, t));
    c = lerp(c, float3(1, .66, .36), smoothstep(.78, 1.05, t));
    return lerp(c, float3(1, .94, .80), smoothstep(1.02, 1.35, t));
}

float lamp(float2 p, float radius)
{
    float2 d = (p - _Pointer.xy) / (radius * PX);
    return exp(-dot(d, d)) * _Pointer.z;
}

float3 embers(float2 u)
{
    float3 sum = 0;
    for (int k = 0; k < 2; k++)
    {
        float size = 38 + 30 * k;
        float2 q = u / size;
        q.y += TIME * (.21 + .08 * k);
        q.x += .16 * sin(q.y * 1.7 + k * 2.1);
        float2 id = floor(q);
        float a = hash(id + 7.3 * k), b = hash(id.yx + 3.1), c = hash(id + 41.7);
        float2 d = (frac(q) - .5 - float2(a - .5, b - .5) * .62) * size;
        float spark = exp(-dot(d, d) / (.55 + .8 * c)) + .22 * exp(-dot(d, d) / (9 + 12 * c));
        sum += heat(.78 + .42 * c) * spark * step(.66, a) * (.55 + .45 * wave(.7 + .001 * floor(400 * b), c));
    }
    return sum;
}

// ---- 只运行一次或在后台运行的通道 ----

float2 slope(float2 c, float period, float seed)
{
    c -= period * floor(c / period);
    float a = 6.2831853 * hash(c + seed);
    return float2(cos(a), sin(a));
}

float clouds(float2 uv, float period, float seed)
{
    float sum = 0, weight = 1;
    for (int k = 0; k < 6; k++)
    {
        float2 p = uv * period, c = floor(p), f = p - c, w = f * f * f * (f * (f * 6 - 15) + 10);
        float2 x = float2(1, 0), y = float2(0, 1);
        sum += weight * lerp(
            lerp(dot(slope(c, period, seed), f), dot(slope(c + x, period, seed), f - x), w.x),
            lerp(dot(slope(c + y, period, seed), f - y), dot(slope(c + 1, period, seed), f - 1), w.x), w.y);
        weight *= .5;
        period *= 2;
        seed += 13.7;
    }
    return sum;
}

// 可无缝平铺的噪声：两张云、一张脊状纹理和逐像素的细颗粒。
float4 bake(V i) : SV_Target
{
    return float4(
        saturate(.5 + .82 * clouds(i.uv, 4, 1.7)),
        saturate(.5 + .82 * clouds(i.uv, 5, 9.2)),
        saturate(1 - 2.1 * abs(clouds(i.uv, 4, 23.1))),
        hash(i.position.xy + .37));
}

float4 blur(V i) : SV_Target
{
    float2 e = _Texel.xy;
    float3 c = _MainTex.Sample(sampler_MainTex, i.uv + e).rgb + _MainTex.Sample(sampler_MainTex, i.uv - e).rgb;
    e.x = -e.x;
    c += _MainTex.Sample(sampler_MainTex, i.uv + e).rgb + _MainTex.Sample(sampler_MainTex, i.uv - e).rgb;
    return float4(c * .25, 1);
}

// ---- 窗口 ----

float3 behind(float2 p)
{
    float2 uv = _Uv.xy + p * _Uv.zw, e = _Texel.xy * .5;
    float3 c = _Scene.Sample(sampler_Scene, uv + e).rgb + _Scene.Sample(sampler_Scene, uv - e).rgb;
    e.x = -e.x;
    return (c + _Scene.Sample(sampler_Scene, uv + e).rgb + _Scene.Sample(sampler_Scene, uv - e).rgb) * .25;
}

float pines(float2 uv) { return uv.y > 1 ? 0 : _Pines.Sample(sampler_Pines, float2(uv.x, max(uv.y, .01))).a; }

// 烟熏玻璃。_Look：侧栏宽度、选中项的中线（逻辑单位）、视差、是否为主窗口。
float4 glass(V i) : SV_Target
{
    float2 p = local(i), u = p / PX, size = _Rect.zw / PX, v = u / size;
    float menu = _Look.w;
    float side = saturate((_Look.x - u.x) * PX + .5);

    // 背后的画面越亮压得越多，任何场景里文字都看得清。
    float3 back = behind(p);
    float level = dot(back, float3(.3, .59, .11));
    back = max(lerp(level.xxx, back, 1.35), 0) * lerp(.42, .15, side) / (1 + 2.4 * level);
    float3 c = lerp(float3(.076, .052, .063), float3(.050, .033, .042), v.y);
    c = lerp(c, float3(.040, .024, .033), side) + back;

    // 贴着底部流动的一层薄烟，只取噪声里平缓的部分。
    float2 w = u / 620;
    float2 pull = noise(w * .8 + TIME * float2(.004, -.006)).rg - .5;
    float a = _Noise.SampleLevel(sampler_Noise, w + pull * .5 + TIME * float2(-.004, .008), 3).r;
    float b = noise(w * 2.4 - pull * .45 + TIME * float2(.006, .013)).g;
    float low = v.y * v.y;
    c += float3(.62, .10, .115) * a * a * lerp(.025 + .13 * low, .03 + .16 * low, side) * (.45 + .55 * GLOW);

    if (menu > .5)
    {
        // 侧栏底部的夜林：远近两层剪影，中间夹着一线余晖。
        float2 f = float2(u.x / _Look.x, (size.y - u.y) / 200);
        float haze = exp(-pow(abs(f.y - .27) * 2.7, 2));
        float horizon = side * smoothstep(1.30, .30, f.y);
        c += horizon * float3(.44, .058, .080) * haze * (.55 + .5 * a) * (.40 + .60 * GLOW);
        c = lerp(c, float3(.112, .024, .038), side * .80 * pines(float2(f.x * .62 + .30 + _Look.z * .010, f.y * 1.02)));
        c += horizon * float3(.52, .080, .075) * haze * smoothstep(.45, .9, b) * .11 * GLOW;
        c = lerp(c, float3(.030, .018, .026), side * pines(float2(f.x * .74 + .02 - _Look.z * .022, f.y * 1.55)));
        c += embers(u) * GLOW * (side * smoothstep(300, 60, size.y - u.y) * .85 + (1 - side) * .28 * smoothstep(130, 0, size.y - u.y));

        // 正文底部的松林是暗刻，平时看不见，指针的光经过时才现出轮廓。
        float2 g = float2((u.x - _Look.x) / 760, (size.y - u.y) / 250), e = float2(.0022, .0044);
        float cut = pines(g - e) - pines(g + e);
        c += (1 - side) * float3(1, .56, .38) * cut * lamp(p, 170) * .20;

        // 侧栏与正文之间的炉缝，选中项旁边最亮。
        float seam = abs(u.x - _Look.x), near = exp(-pow((u.y - _Look.y) / 74, 2));
        c *= 1 - .42 * (1 - side) * exp(-seam / 9);
        c += heat(.40 + .64 * near + .14 * (b - .5)) * exp(-seam * 2.1) * (.26 + .98 * near) * (.4 + .6 * GLOW);
        c += float3(.9, .15, .13) * exp(-seam / 12) * near * .13 * GLOW;
    }

    // 指针像一盏提灯，照亮附近的玻璃和细颗粒。
    float grain = _Noise.Load(int3((int2)p & 511, 0)).a - .5;
    c += float3(.30, .150, .120) * lamp(p, 210) * (.24 + .08 * grain) + grain * .008;

    // 上沿受光，下沿收暗，一道微光沿边框缓慢行走。
    float2 rim = min(p, _Rect.zw - p);
    float edge = min(rim.x, rim.y), line1 = saturate(1.5 * ceil(PX * .75) - edge);
    float track = frac(atan2(v.y - .5, v.x - .5) / 6.2831853 - TIME * .048);
    float glint = exp(-pow(track * 15, 2)) + exp(-pow((1 - track) * 60, 2));
    float3 trim = lerp(float3(.42, .34, .35), float3(.17, .12, .14), v.y) * (.62 + .5 * level);
    trim += heat(.95) * (glint * .85 * GLOW * step(.001, menu) + lamp(p, 150) * .75);
    c = lerp(c, trim, line1 * .92);

    // 换页时一道斜光从左上扫过。
    float sweep = u.x * .8 + u.y * .55 - _Look.x * .8 - lerp(-120, 1080, _Frame.w);
    c += (1 - side) * float3(.95, .46, .36) * exp(-pow(sweep / 72, 2)) * .10 * GLOW * menu;
    return finish(i, c, 1);
}

// 玻璃四周的斜面，把背后的清晰画面折进来，朝上和朝左的面更亮。_Look.x：斜面宽度（像素）。
float4 bezel(V i) : SV_Target
{
    float2 p = local(i), far = _Rect.zw - p;
    float2 rim = min(p, far);
    float edge = min(rim.x, rim.y), k = saturate(1 - edge / _Look.x);
    float2 n = rim.x < rim.y ? float2(p.x < far.x ? -1 : 1, 0) : float2(0, p.y < far.y ? -1 : 1);
    float3 c = _Scene.Sample(sampler_Scene, _Uv.xy + (p - n * k * k * 34 * PX) * _Uv.zw).rgb;
    float facing = dot(n, float2(-.34, -.94)), level = dot(c, float3(.3, .59, .11));
    c = lerp(level.xxx, c, 1.25) * (.60 + .34 * facing) / (1 + .7 * level) + float3(.150, .112, .120) * (1 + .85 * facing);
    c += float3(1, .50, .34) * lamp(p, 130) * .34;

    // 斜面和平面相接的折线。
    float fold = saturate(1.2 - abs(edge - _Look.x + 1) / ceil(PX * .5));
    c = lerp(c, float3(.62, .52, .52) * (.55 + .45 * facing), fold * .30);
    float keep = saturate(_Look.x - edge + .5) * lerp(.55, .92, k);
    return finish(i, c * keep, keep);
}

// 窗外的投影。_Look：扩散距离（像素）、投影强度、贴着下沿的余烬强度。
float4 shade(V i) : SV_Target
{
    float2 p = local(i);
    float d = outside(p, _Box), away = max(d, 0) / _Look.x;
    float fall = saturate(1 - away);
    float2 u = (p - _Box.xy) / PX;
    float bed = noise(float2(u.x / 380 + TIME * .012, TIME * .019)).r;
    float below = smoothstep(-26, 6, (p.y - _Box.y - _Box.w) / PX);
    float3 light = float3(.72, .140, .095) * exp(-away * 5) * fall * below * (.30 + .70 * smoothstep(.32, .85, bed)) * _Look.z * GLOW;
    return finish(i, light * step(0, d), fall * fall * fall * _Look.y * step(0, d));
}

// 分区面板上的光：上沿的一线高光，靠近指针的边框被照亮，换页时从左向右点燃。_Look.x：线宽（像素）。
float4 rimlight(V i) : SV_Target
{
    float2 p = local(i), rim = min(p, _Rect.zw - p);
    float edge = saturate(_Look.x + .5 - min(rim.x, rim.y)), x = p.x / _Rect.z;
    float near = lamp(p, 135);
    float front = (p.x * .8 + p.y * .4) / PX - lerp(-90, 900, _Frame.w);
    float ignite = exp(-pow(front / 58, 2)) * GLOW;
    float3 c = float3(1, .50, .34) * edge * (near * .95 + ignite);
    c += float3(.95, .36, .26) * (near * near * .040 + ignite * .035);
    c += float3(1, .86, .82) * saturate(_Look.x + .5 - p.y) * (.05 + .24 * exp(-pow((x - .16) / .20, 2)));
    c += float3(1, .86, .82) * exp(-p.y / PX / 26) * smoothstep(.75, 0, x) * .022;
    return finish(i, c, 0);
}

// 开关菜单时用原画面盖住菜单不可见的部分。_Look：进度、火线起点（像素）、是否在烧掉菜单。
// 打开时火线扫过的地方露出菜单，关闭时火线扫过的地方露出游戏画面。
float4 cover(V i) : SV_Target
{
    float2 p = local(i), u = p / PX;
    float2 pull = noise(u / 420 + TIME * .03).rg - .5;
    float n = _Noise.SampleLevel(sampler_Noise, u / 760 + pull * .10, 2).r * .80 + noise(u / 210).b * .20;
    float2 way = (p - _Look.yz) / _Rect.zw;
    float close1 = _Look.w;

    // d 大于 0 的一侧还没烧到，小于 0 的一侧已经烧过。无论从哪里烧起，都在进度走完时到达最远的角。
    float last = length(max(_Look.yz, _Rect.zw - _Look.yz) / _Rect.zw) * .95 + .46;
    float d = length(way) * .95 + (n - .5) * .62 - lerp(-.36, last, _Look.x);
    float ahead = smoothstep(-.003, .003, d);
    float2 haze = pull * smoothstep(.24, 0, abs(d)) * 34 * PX;
    float3 c = _Scene.Sample(sampler_Scene, _Uv.xy + (p + haze) * _Uv.zw).rgb;

    // 火线前方先焦黑，再裂出余烬；火线后方很快冷却。
    float ash = smoothstep(.13, .008, d) * ahead * (.70 + .30 * smoothstep(.3, .7, noise(u / 90).r));
    float3 crack = heat(.62) * smoothstep(.10, .02, d) * smoothstep(.56, .80, noise(u / 130 + pull * .2).b) * .55 * ahead;
    float3 light = heat(1.32 - abs(d) * 20) * exp(-pow(d / .013, 2)) * 1.25;
    light += heat(.80) * exp(-abs(d) / (d > 0 ? .020 : .050)) * .50;
    light *= .35 + .65 * GLOW;

    float3 opening = c * (1 - .92 * ash) * ahead + crack + light, closing = c * (1 - ahead) + crack + light;
    return finish(i, lerp(opening, closing, close1), lerp(ahead, 1 - ahead + .92 * ash, close1));
}

// ---- 控件 ----

// 受热的铁。_Look：基础温度、悬停、点击余热、冷却时的不透明度。
// _More：是否向右烧散、描边强度、冷态提亮。
float4 iron(V i) : SV_Target
{
    float2 p = local(i), q = p - _Box.xy, u = q / PX, size = _Box.zw / PX;
    float2 w = (p + _Rect.xy) / PX;
    float d = outside(p, _Box) / PX, edge = -d, x = u.x / size.x;
    float body = saturate(.5 - d * PX);

    float2 pull = noise(w / 300 + TIME * float2(.013, -.009)).rg - .5;
    float flow = _Noise.SampleLevel(sampler_Noise, w / float2(280, 170) + pull * .4 + TIME * float2(-.028, .016), 2).r;
    float vein = noise(w / float2(210, 130) - pull * .6 + TIME * float2(-.021, -.013)).b;
    float rim = exp(-max(edge, 0) / 2.4);
    float near = lamp(p, 62);

    float t = _Look.x * (.86 + .30 * flow + .20 * vein * vein) * lerp(1, 1.10 - .62 * x * x, _More.x);
    t += _Look.y * (near * (.17 + .36 * rim) + .05 + .07 * rim);
    t += _Look.z * (.30 + .5 * flow + .3 * rim);
    float hot = smoothstep(.02, .34, t);

    // 冷态是磨砂的深色铁面，细纹沿水平方向拉丝。
    float brush = noise(float2(w.x / 620, w.y / 23)).g - .5;
    float3 cold = lerp(float3(.200, .150, .165), float3(.118, .083, .097), saturate(q.y / _Box.w)) * (1 + _More.z) + brush * .028;
    float3 c = lerp(cold, heat(t), hot);
    c *= lerp(1, .76 + .40 * saturate(1 - q.y / _Box.w), hot);

    float px = 1 / PX;
    float top = saturate(1.5 - u.y / px), bottom = saturate(1.5 - (size.y - u.y) / px);
    float line1 = saturate(1.5 - edge / px);
    c += line1 * _More.y * (float3(.17, .125, .130) * (1 + _More.z) * (1 - hot) + heat(t + .34) * hot * .30);
    c += top * (float3(.13, .11, .11) + hot * float3(.34, .20, .15));
    c *= 1 - .38 * bottom;
    c += heat(.9) * line1 * _Look.y * near * .65 * (1 - .4 * hot);

    // 选中行向右烧散：先降温，再被流动的噪声咬出缺口。只是悬停时没有温度，不烧散。
    float torn = _More.x * smoothstep(0, .2, _Look.x + _Look.z);
    float bite = (noise(w / float2(120, 64) + pull * .5 + TIME * float2(-.05, .012)).r - .5) * .42;
    float burn = x + (bite + (flow - .5) * .30) * smoothstep(.10, .75, x);
    float keep = lerp(1, smoothstep(.96, .30, burn) * smoothstep(1, .84, x), torn);
    c += torn * heat(.98) * exp(-pow((burn - .66) / .10, 2)) * .13 * GLOW * smoothstep(.25, .6, x);

    float solid = body * keep * saturate(_Look.w + hot);
    float halo = (exp(-max(d, 0) / 3.2) * .28 + exp(-max(d, 0) / 9) * .15) * (1 - body);
    halo *= smoothstep(.12, .62, t) * lerp(1, keep, torn) * saturate(1 - max(d, 0) / 13);
    return finish(i, c * solid + heat(min(t, .66)) * halo * GLOW, solid);
}

// 槽里的光液。_Look：当前比例、残影比例、液面起伏、刻度数。_Tint 为亮色，_Deep 为暗色。
float4 fluid(V i) : SV_Target
{
    float2 p = local(i), q = p - _Box.xy, u = q / PX, size = _Box.zw / PX;
    float d = outside(p, _Box) / PX, live = _Look.z;
    float body = saturate(.5 - d * PX);
    float y = saturate(q.y / _Box.w);

    float end = _Look.x * size.x, any = step(.004, _Look.x);
    float lip = end + (wave(.9, u.y / 15) + .6 * wave(1.7, u.y / 9)) * .8 * live * any * step(_Look.x, .996);
    float fill = saturate((lip - u.x) * PX + .5) * step(.0005, _Look.x);
    float ghost = saturate((_Look.y * size.x - u.x) * PX + .5) * (1 - fill);

    float3 c = lerp(float3(.020, .011, .016), float3(.066, .044, .053), y);
    c *= 1 - .45 * exp(-u.y / 1.8);
    float2 pull = noise(u / 320 + TIME * float2(-.036, .02)).rg - .5;
    float a = noise(u / float2(330, 120) + pull * .7 + TIME * float2(-.062, 0)).r;
    float b = noise(u / float2(240, 96) - pull * .8 + TIME * float2(-.095, .016)).b;
    float along = saturate(u.x / max(end, 1));
    float3 liquid = lerp(_Deep.rgb, _Tint.rgb, saturate(.16 + .62 * along + .55 * (a - .35)));
    liquid += _Tint.rgb * pow(b, 5) * lerp(.10, .55, live);
    liquid *= 1.10 - .52 * y;
    liquid += float3(1, .95, .9) * exp(-pow((y - .24) / .11, 2)) * lerp(.10, .26, live);
    float gap = max(lip - u.x, 0);
    liquid += lerp(_Tint.rgb, 1, .60) * (exp(-gap / 9) * .55 + exp(-gap / 1.1) * .45) * lerp(.45, 1, live);
    c = lerp(c, liquid, fill);
    c = lerp(c, lerp(float3(.55, .20, .10), float3(1, .72, .42), a) * .85, ghost);
    float cell = frac(u.x / size.x * _Look.w + .5) - .5;
    float mark = saturate(1 - abs(cell) * _Box.z / _Look.w) * step(4, u.x) * step(4, size.x - u.x);
    c = lerp(c, float3(.03, .015, .02), mark * .55);

    // 光从液面溢到槽外，前端再飘起几颗火星。
    float2 h = u - float2(clamp(u.x, 0, end), clamp(u.y, 0, size.y));
    float spill = exp(-dot(h, h) / 26) * .17 * any * (.4 + .6 * along);
    float2 g = (u - float2(end, size.y * .5)) / float2(17, 11);
    float flare = exp(-dot(g, g)) * lerp(.30, .46, live) * any;
    float3 light = _Tint.rgb * (spill + flare);
    for (int k = 0; k < 5; k++)
    {
        float life = frac(TIME * (.40 + .055 * k) + k * .37), way = hash(float2(k, 3.7)) - .5;
        float2 s = u - float2(end - 3 - 20 * life * (.4 + way + .5), size.y * .4 - 20 * life - 3 * way);
        light += lerp(_Tint.rgb, 1, .6) * exp(-dot(s, s) / .75) * (1 - life) * 1.4 * live * any;
    }
    return finish(i, c * body + light * GLOW * (1 - body * .72), body);
}

// ---- 游戏图片 ----

// 游戏图集没有多级贴图，缩小显示会有锯齿。按像素覆盖的范围取 16 个样本求平均。
float4 picture(float2 t, float2 span)
{
    float4 sum = 0;
    for (int y = 0; y < 4; y++)
    {
        for (int x = 0; x < 4; x++)
        {
            float2 s = t + (float2(x, y) - 1.5) * .25 * span;
            float inside = step(0, s.x) * step(s.x, 1) * step(0, s.y) * step(s.y, 1);
            float4 c = _MainTex.SampleLevel(sampler_MainTex, _Uv.xy + float2(s.x, 1 - s.y) * _Uv.zw, 0) * float4(1, 1, 1, inside);
            sum += float4(c.rgb * c.a, c.a);
        }
    }
    return sum / 16;
}

float cutout(float2 t)
{
    float inside = step(0, t.x) * step(t.x, 1) * step(0, t.y) * step(t.y, 1);
    return _MainTex.SampleLevel(sampler_MainTex, _Uv.xy + float2(t.x, 1 - t.y) * _Uv.zw, 0).a * inside;
}

// 图标格。_Tint 是辉光颜色，_Deep 是图案自身的染色。_Look：悬停、选中、获取时的闪光、常驻流光。
// _More：格子的左上角和边长（像素）、是否有底格。
float4 tile(V i) : SV_Target
{
    float2 p = local(i), t = (p - _Box.xy) / _Box.zw, span = 1 / _Box.zw;
    float4 frame = float4(_More.xy, _More.zz);
    float2 u = (p - _More.xy) / PX;
    float size = _More.z / PX, d = outside(p, frame) / PX;
    float body = saturate(.5 - d * PX) * _More.w;
    float active1 = saturate(_Look.x + _Look.y);

    float2 g = (u - float2(size * .5, size * .72)) / (size * .56);
    float pool = exp(-dot(g, g) * 1.7);
    float3 c = lerp(float3(.050, .031, .040), float3(.086, .056, .069), u.y / size);
    c += _Tint.rgb * pool * (.16 + .26 * active1);
    float line1 = saturate(1.5 + d * PX);
    c = lerp(c, _Tint.rgb * lerp(.42, 1, active1), line1 * lerp(.42, .92, active1));
    float bar = saturate((u.y - size + 2) * PX + .5);
    c = lerp(c, _Tint.rgb * (1 + .25 * active1), bar);

    // 投影和描边都由图案自身的轮廓得到，图标像立在格子里。
    float shadow = 0, halo = 0;
    for (int k = 0; k < 12; k++)
    {
        float2 dir;
        sincos(k * .5235988, dir.x, dir.y);
        shadow += cutout(t - (float2(0, 2.6) + dir * 1.9) * PX * span);
        halo += cutout(t + dir * 2.3 * PX * span) + cutout(t + dir * 1.1 * PX * span);
    }
    float4 icon = picture(t, span);
    icon.rgb *= _Deep.rgb;
    c *= 1 - .62 * shadow / 12;
    float3 light = _Tint.rgb * saturate(halo / 24) * (1 - icon.a) * (.85 * active1 + 1.6 * _Look.z) * (.35 + .65 * GLOW);
    light += _Tint.rgb * exp(-dot(g, g) * 2.2) * (1 - icon.a) * (1 - _More.w) * (.10 + .10 * active1) * (.35 + .65 * GLOW);

    float phase = frac(TIME * .36 + hash(floor(_Rect.xy / PX)) * .8) * 2.6 - .8;
    float band = exp(-pow((t.x * .72 + t.y * .5 - phase) / .13, 2));
    float3 foil = lerp(_Tint.rgb, .5 + .5 * cos(6.2831853 * (t.x * .9 + t.y * .7 + float3(0, .33, .67))), .30);
    icon.rgb += foil * band * icon.a * (.62 * active1 + .50 * _Look.w) * GLOW;
    icon.rgb = lerp(icon.rgb, lerp(_Tint.rgb, 1, .78) * icon.a, _Look.z * .85);

    float3 color = (c * (1 - icon.a) + icon.rgb) * body + icon.rgb * (1 - body);
    float alpha = max(body, icon.a);
    float r = length(u - size * .5) / size, ring = 1 - _Look.z;
    // 波纹在碰到绘制区域的边界之前就要消失，否则会被切出方角。
    light += _Tint.rgb * exp(-pow((r - .35 - .85 * ring) / .07, 2)) * smoothstep(.76, .54, r) * _Look.z * _Look.z * 1.3 * GLOW;
    light += _Tint.rgb * exp(-max(d, 0) / 5) * (1 - body) * .30 * active1 * GLOW * _More.w;
    return finish(i, color + light, alpha);
}

// ---- 立绘 ----

#define TAU 6.2831853

// 法阵上的十二个符号，纵向朝外，每个五段直线（起点、终点）。依次为：
// 火、水银、猎箭、松树、狼爪、月杖、轮、铁、枝杈、折线、沙漏、锑。
static const float4 STROKES[60] =
{
    float4(-.55, -.05, .55, -.05), float4(.55, -.05, 0, 1), float4(0, 1, -.55, -.05), float4(0, -.05, 0, -1), float4(-.36, -.56, .36, -.56),
    float4(-.50, 1, -.14, .52), float4(.50, 1, .14, .52), float4(0, -.26, 0, -1), float4(-.34, -.64, .34, -.64), float4(0, -.26, 0, -1),
    float4(0, -1, 0, 1), float4(0, 1, -.42, .48), float4(0, 1, .42, .48), float4(-.36, -.42, .36, -.42), float4(-.36, -.74, .36, -.74),
    float4(0, -1, 0, 1), float4(0, 1, -.42, .40), float4(0, 1, .42, .40), float4(0, .35, -.56, -.40), float4(0, .35, .56, -.40),
    float4(-.54, 1, -.26, -.90), float4(0, 1, 0, -.50), float4(.54, 1, .26, -.90), float4(-.60, .50, .60, .50), float4(0, 1, 0, -.50),
    float4(0, -.05, 0, -1), float4(-.36, -.56, .36, -.56), float4(-.50, .45, -.50, 1), float4(.50, .45, .50, 1), float4(0, -.05, 0, -1),
    float4(0, -1, 0, 1), float4(-.30, 1, .30, 1), float4(-.30, -1, .30, -1), float4(-.70, 0, .70, 0), float4(0, -1, 0, 1),
    float4(.20, -.06, .60, .90), float4(.60, .90, .08, .74), float4(.60, .90, .62, .36), float4(.20, -.06, .60, .90), float4(.20, -.06, .60, .90),
    float4(0, -1, 0, 1), float4(0, -.10, -.50, .80), float4(0, -.10, .50, .80), float4(-.32, -1, .32, -1), float4(0, -1, 0, 1),
    float4(-.46, .95, .50, .95), float4(.50, .95, -.50, -.95), float4(-.50, -.95, .46, -.95), float4(-.40, 0, .40, 0), float4(-.40, 0, .40, 0),
    float4(-.50, .95, .50, .95), float4(.50, .95, -.50, -.95), float4(-.50, -.95, .50, -.95), float4(.50, -.95, -.50, .95), float4(-.50, .95, .50, .95),
    float4(0, -.04, 0, 1), float4(-.40, .50, .40, .50), float4(-.20, 1, .20, 1), float4(0, -.04, 0, 1), float4(0, -.04, 0, 1)
};

// 符号里的圆弧：圆心、半径、朝外一侧是否开口。半径为 0 表示没有。
static const float4 ARCS[12] =
{
    float4(0, 0, 0, 0), float4(0, .14, .40, 0), float4(0, 0, 0, 0), float4(0, 0, 0, 0), float4(0, 0, 0, 0), float4(0, .45, .50, 1),
    float4(0, 0, .46, 0), float4(-.10, -.42, .46, 0), float4(0, 0, 0, 0), float4(0, 0, 0, 0), float4(0, 0, 0, 0), float4(0, -.50, .46, 0)
};

float rune(float2 p, int kind)
{
    float4 arc = ARCS[kind];
    float2 q = p - arc.xy;
    float d = arc.z > 0 ? max(abs(length(q) - arc.z), q.y * arc.w) : 9;
    for (int k = 0; k < 5; k++)
    {
        float4 s = STROKES[kind * 5 + k];
        float2 v = s.zw - s.xy, w = p - s.xy;
        d = min(d, length(w - v * saturate(dot(w, v) / dot(v, v))));
    }
    return d;
}

// 往法阵里添一笔，d 是到笔画中线的像素距离。x 累加线条，y 累加线条四周的光。
void etch(inout float2 ink, float d, float pen, float power)
{
    ink += float2(saturate(max(pen, 1) * .5 + .5 - d) * min(pen, 1), exp(-max(d, 0) / (2.4 * pen + PX)) * .30) * power;
}

// 圆环上手绘的断口，返回到断口边缘的弧长，断口内为负。
float breaks(float spin, float count, float seed)
{
    float id = floor(spin * count), h = hash(float2(id - count * floor(id / count), seed));
    return h < .3 ? 9 : (abs(frac(spin * count) - .25 - .5 * h) - .03 - .05 * frac(h * 7.3)) / count * TAU;
}

// 横穿圆环的一对短划。
float stitch(float spin, float count, float r, float ring, float reach)
{
    float x = (frac(spin * count) - .5) / count * TAU * r;
    return max(abs(abs(x) - .016), abs(r - ring) - reach);
}

// 沿圆周行走的流光，头部最亮，身后拖着尾巴。a 是所在的角度（圈）。
float comet(float a)
{
    float behind1 = frac(TIME * .08 - a);
    return max(exp(-7 * behind1), exp(-70 * (1 - behind1)));
}

// 主环在某个方向上的亮度。
float halo(float2 outward)
{
    float flow = _Noise.SampleLevel(sampler_Noise, outward * .11 + TIME * float2(.004, .007), 2).r;
    float aim = dot(outward, float2(.62, -.78)) * .5 + .5;
    return _More.y * (lerp(.42, 1, aim) * (.70 + .60 * flow) + .45 * comet(atan2(outward.x, -outward.y) / TAU)) * (.97 + .05 * wave(.21, 0));
}

// 小红身后的法阵。g 以主环半径为 1，向右、向下为正；size 是主环半径（像素），pen 是线宽（像素）；
// lean 是指针带来的错位，让符文带浮在其他层前面；turn 是附加的转角（圈），draw 是画出的进度，near 是指针的光。
struct Circle
{
    float2 ink;     // 线条、线条四周的光
    float veil;     // 对底色的遮挡
    float seat;     // 月相的底座，盖住从底下穿过的主环
    float lead;     // 主环画到哪里，已画出的部分为正（半圈）
    float3 moon;    // 月相自身的颜色
};

Circle circle(float2 g, float2 lean, float size, float pen, float turn, float draw, float near)
{
    float r = length(g), a = atan2(g.x, -g.y) / TAU;
    float around = abs(a) * 2;
    float2 ink = 0;

    // 每十秒从中心荡开一圈能量，只点亮经过的线条。
    float crest = frac(TIME * .1) * 2.5;
    float boost = 1 + 1.5 * near + .8 * exp(-pow((r - crest) / .12, 2)) * saturate(1.9 - crest);

    // 月相、星线和徽记是一组，一起转动。关闭动效时满月停在右上方。
    float spin = a + turn - TIME * .004 + .57, node = floor(spin * 6 + .5), off = (spin * 6 - node) / 6 * TAU;
    float phase = frac(node / 6 + .01) - .01;
    float2 q = r * float2(sin(off), cos(off)), m = q - float2(0, 1), badge = q - float2(0, 1.53);
    float born = smoothstep(.20 + .45 * phase, .34 + .45 * phase, draw);

    float orb = length(m), seat = saturate((.100 - orb) * size + .5) * born;
    float limb = sqrt(max(.0050 - m.y * m.y, 0)) * cos(TAU * phase);
    float globe = saturate((.0707 - orb) * size + .5);
    float moon = saturate((m.x * (phase < .49 ? 1 : -1) - limb) * size + .5) * globe * step(.01, phase);

    float band = smoothstep(1.115, 1.13, r) * smoothstep(1.345, 1.33, r);
    float open = (1 - band) * (1 - seat);

    // 六芒星的线恰好在月相处相交。以星角的中线折叠后，只需要算两条线。
    float fold = TAU / 12 - abs(off);
    float2 s = r * float2(sin(fold), cos(fold));
    float along = dot(s, float2(.5, -.8660254)), across = dot(s, float2(.8660254, .5));
    float grown = saturate((lerp(.7, 1.8, smoothstep(.10, .75, draw)) - r) * 14);
    float star = min(length(float2(max(abs(along) - 1.5, 0), across - .8660254)), abs(s.y - .8660254));
    float nested = min(length(float2(max(abs(along) - 1.42, 0), across - .820)), abs(s.y - .820));
    float bead = length(s - float2(0, 1.7320508)), clear1 = saturate((bead - .036) * size + .5);
    if (off < 0) star = max(star, .018 - abs(along + 1.17));
    etch(ink, star * size, pen, .46 * open * clear1 * grown * boost);
    etch(ink, nested * size, pen * .55, .26 * open * grown * boost);
    if (off > 0) etch(ink, max(abs(abs(along + 1.21) - .016), abs(across - .866) - .040) * size, pen, .46 * grown * boost);

    // 星角尖上的小环。
    etch(ink, abs(bead - .036) * size, pen, .52 * grown * boost);
    etch(ink, max(bead - .012, 0) * size, pen, .60 * grown * boost);

    // 六枚徽记，用短线连在符文带和外环之间。
    float medal = length(badge);
    etch(ink, abs(medal - .128) * size, pen, .42 * born * boost);
    etch(ink, abs(medal - .150) * size, pen * .5, .22 * born * boost);
    etch(ink, max(abs(q.x), abs(abs(q.y - 1.53) - .176) - .026) * size, pen * .8, .34 * born * boost);
    if (medal < .125) etch(ink, rune(badge / .074, (int)(phase * 6 + .5) * 2 + 1) * .074 * size, pen * .9, .62 * born * boost);

    // 符文带反向转动，符文各自明暗，流光经过时一起烧亮。
    g += lean;
    r = length(g);
    a = atan2(g.x, -g.y) / TAU;
    around = abs(a) * 2;
    float belt = a - turn + TIME * .006, slot = floor(belt * 28), own = slot - 28 * floor(slot / 28);
    float turned = (frac(belt * 28) - .5) / 28 * TAU;
    float2 cell = float2(r * sin(turned), r * cos(turned) - 1.222) / .0575;
    float luck = hash(float2(own, 4.1)), pulse = .5 + .5 * wave((50 + floor(90 * luck)) * .001, luck * 7);
    float passed = comet((slot + .5) / 28 + turn - TIME * .006);
    float woke = smoothstep(0, .10, draw - .25 - .55 * hash(float2(own, 8.7)));
    float gem = own - 7 * floor(own / 7);
    float mark = gem < .5
        ? min(abs(abs(cell.x) + abs(cell.y) - .72) * .7071, length(cell) - .10)
        : rune(cell, (int)fmod(own * 5 + 2, 12));
    etch(ink, max(mark, 0) * .0575 * size, pen * .9, woke * (.30 + .42 * pulse * pulse + .75 * passed) * boost);

    float rising = saturate((smoothstep(.12, .90, draw) * 1.02 - 1 + around) * 60);
    float gap = breaks(belt, 9, 2.3) * r;
    etch(ink, abs(r - 1.130) * size, pen * .7, .34 * rising * boost * (1 - seat));
    etch(ink, max(abs(r - 1.312), -gap) * size, pen, .46 * rising * boost);
    etch(ink, abs(r - 1.335) * size, pen * .5, .24 * rising * boost);
    etch(ink, stitch(belt + .018, 4, r, 1.312, .045) * size, pen, .5 * rising * boost);

    // 主环内侧的刻度，每六格一根长的。
    g -= lean;
    r = length(g);
    a = atan2(g.x, -g.y) / TAU;
    float lead = smoothstep(.05, .80, draw) * 1.02 - abs(a) * 2, swept = saturate(lead * 60);
    float dial = a - turn * 1.6 - TIME * .010, tick = floor(dial * 72);
    float length1 = frac(tick / 6 + .08) < .166 ? .026 : .012;
    float notch = max(abs(frac(dial * 72) - .5) / 72 * TAU * r, abs(r - .962 + length1) - length1);
    etch(ink, notch * size, pen * .7, .36 * swept * boost * (1 - seat));

    // 最外圈的断弧和细刻度，在星角的小环处让开。
    float rim = a + turn * .6 + TIME * .005;
    float torn = breaks(rim, 7, 5.9) * r;
    etch(ink, max(abs(r - 1.7320508), -torn) * size, pen, .34 * swept * boost * clear1);
    etch(ink, stitch(rim + .06, 5, r, 1.7320508, .040) * size, pen, .40 * swept * boost);
    float grade = max(abs(frac(rim * 180) - .5) / 180 * TAU * r, abs(r - 1.785) - .012);
    etch(ink, grade * size, pen * .6, .22 * swept * boost);
    etch(ink, abs(r - 1.812) * size, pen * .5, .18 * swept * boost);

    // 月相最后叠加，盖住从底下穿过的线。
    ink *= 1 - seat * .85;
    etch(ink, abs(orb - .100) * size, pen, .80 * born * boost);
    ink.y += exp(-orb * orb / .012) * .36 * born * step(.01, phase);
    float2 face = m / .0707;
    float maria = _Noise.SampleLevel(sampler_Noise, face * .06 + node * .23, 0).r * .5 + _Noise.SampleLevel(sampler_Noise, face * .19 + node * .41, 0).g * .5;

    Circle o;
    o.ink = ink;
    o.veil = max(max(band * .40 * smoothstep(.1, .5, draw), seat * .9), .5 * saturate((.128 - medal) * size) * born);
    o.seat = seat;
    o.lead = lead;
    // 没有被照亮的一面留一点微光，新月也看得出是个球。
    float bulge = sqrt(saturate(1 - dot(face, face)));
    o.moon = lerp(float3(.25, .040, .052) * (1.15 - .75 * bulge), heat(.76 + .22 * bulge - .20 * smoothstep(.36, .68, maria) + .07 * boost), moon) * globe * born;
    return o;
}

// 人物身后的一切：暗红的月面、薄烟、人物的投影、法阵和火星。
// p、v：绘制区域内的像素位置和比例；t、unit：立绘的取样位置和投影偏移的单位；big：相对侧栏的放大倍数。
float3 backdrop(float2 p, float2 v, float2 t, float2 unit, float big)
{
    // 到主环的距离，向外为正。大图里的光晕按比例放宽，环线只略微加粗。
    float2 g = (v - _Look.yz) * float2(_Rect.z / _Rect.w, 1);
    float r = length(g), off = (r - _More.x) * _Rect.w / PX;
    float2 outward = g / max(r, .001), disc = g / _More.x;
    float wide = off / big, thin = off / sqrt(big), moon = smoothstep(1, -1, thin);

    float2 pull = _Noise.SampleLevel(sampler_Noise, disc * .16 + TIME * float2(.006, -.004), 1).rg - .5;
    float smoke = _Noise.SampleLevel(sampler_Noise, disc * .13 + pull * .22 + TIME * float2(-.005, .009), 2).r;
    float maria = _Noise.SampleLevel(sampler_Noise, disc * .21 + .37, 2).g * .7 + _Noise.SampleLevel(sampler_Noise, disc * .74 + .11, 0).r * .3;
    float3 c = lerp(float3(.054, .034, .043), float3(.034, .020, .029), v.y);
    c += float3(.235, .046, .066) * exp(-dot(disc, disc) * .75) * lerp(.42, 1, moon) * (.62 + .38 * GLOW);
    c += float3(.30, .050, .066) * moon * (smoothstep(.62, .36, maria) - .35) * .22;
    c += float3(.62, .095, .110) * smoke * smoke * exp(-abs(wide) / 34) * lerp(.55, .30, moon) * (.35 + .65 * GLOW);

    float shadow = 0;
    for (int k = 0; k < 12; k++)
    {
        float2 dir;
        sincos(k * .5235988 + .2, dir.x, dir.y);
        shadow += cutout(t - (float2(5, 7) + dir * ((k & 1) ? 9 : 4.5)) * unit);
    }

    // 侧栏里的图小，线条相对更粗更亮才看得清。
    float size = _More.x * _Rect.w, small = smoothstep(2.5, 1, big);
    float2 lean = clamp(_Pointer.xy / _Rect.zw - .5, -1, 1) * saturate(_Pointer.z) * _Look.w * .030;
    Circle o = circle(disc, lean, size, PX * lerp(.62, .70, small) * sqrt(big), _More.z, _More.w, lamp(p, 52 * sqrt(big)));
    c *= (1 - .62 * shadow / 12) * (1 - o.veil);

    // 主环右上方最亮，沿圆周缓慢明暗起伏，另有一道流光绕着它走。它自己发光，不受人物的投影影响。
    // 画出主环时光晕柔和地跟在后面，两端各有一颗亮点。
    float aim = dot(outward, float2(.62, -.78)) * .5 + .5;
    float bloom = exp(min(wide, 0) / 17) * exp(-max(wide, 0) / 7), follow = smoothstep(-.03, .12, o.lead + .12 * smoothstep(.7, .8, _More.w));
    float3 ring = heat(lerp(.84, 1.20, GLOW)) * exp(-thin * thin / 1.1) * (.70 + .30 * GLOW) * saturate(o.lead * 60);
    ring += float3(1, .36, .23) * exp(-abs(wide) / 2.6) * .54 * GLOW * follow;
    ring += float3(.82, .105, .125) * bloom * .56 * GLOW * follow;
    float2 tip = float2(o.lead * 3.1415927 * size / PX / big, wide);
    ring += (heat(1.3) * exp(-dot(tip, tip) / 3.5) * 1.6 + float3(1, .30, .20) * exp(-dot(tip, tip) / 60) * .7) * smoothstep(.80, .70, _More.w) * smoothstep(.05, .12, _More.w);
    c += ring * halo(outward) * (1 - o.seat);

    float etched = o.ink.x * _More.y * lerp(.72, 1.12, aim) * lerp(1, 1.22, small);
    c += heat(.50 + .52 * etched) * etched * (.55 + .45 * GLOW);
    c += float3(.90, .135, .125) * o.ink.y * _More.y * lerp(.6, 1.1, aim) * .62 * GLOW;
    c += o.moon * min(_More.y, 1);
    c += embers(p / PX / 1.6) * float3(1, .58, .42) * GLOW * exp(-pow(wide / 30, 2)) * smoothstep(1, .5, v.y) * .85 * _More.w;
    return c;
}

// 立绘。人物立在法阵前面，法阵的光从背后勾出轮廓；人物自己有受光边、呼吸和衣摆。
// _Look：底部淡出的起点（占高度的比例，1 为不淡出，改用一层薄雾）、法阵圆心（占区域的比例）、动作幅度。
// _More：主环半径（占区域高度的比例）、亮度、附加的转角（圈）、法阵画出的进度。
float4 portrait(V i) : SV_Target
{
    float2 p = local(i), v = p / _Rect.zw, u = p / PX;
    float2 t = (p - _Box.xy) / _Box.zw, span = 1 / _Box.zw;
    float big = max(_Rect.w / PX / 188, 1);
    float2 unit = PX * span * big * .62;

    float cloak = smoothstep(.46, .98, t.y), tail = smoothstep(.52, 1, t.x) * smoothstep(.38, .75, t.y);
    float hood = smoothstep(.22, 0, t.y);
    t.x += _Look.w * ((wave(.11, t.y * .55) * .0065 + wave(.19, t.y * .9 + .2) * .0025) * cloak
        + wave(.14, t.x * .6 + .3) * .0070 * tail + wave(.09, .1) * .0034 * hood);
    t.y += _Look.w * (wave(.21, 0) * .0021 * smoothstep(1, .35, t.y) + wave(.16, t.x * .8) * .0052 * tail);

    // 原图的黑色毛边只有八成多不透明，补实以后法阵才不会从里面透出来。
    float4 body = picture(t, span);
    body.a = saturate(body.a * 1.18);

    // 法阵只在人物没有挡住的地方才需要计算。
    float3 c = 0;
    [branch] if (body.a < .999) c = backdrop(p, v, t, unit, big) * (1 - body.a);

    // 光从指针的方向来，轮廓朝光的一侧被勾亮；指针不在菜单上时由右上方补光。
    // 靠近主环的轮廓再从背后透出一层暖光。
    float2 g = (v - _Look.yz) * float2(_Rect.z / _Rect.w, 1), outward = g / max(length(g), .001);
    float wide = (length(g) - _More.x) * _Rect.w / PX / big;
    float2 toward = lerp(float2(.62, -.78), normalize(_Pointer.xy - p + .001), saturate(_Pointer.z)), edge = unit / sqrt(big);
    float rim = 0, soft = 0, back = 0;
    for (int n = 1; n <= 5; n++)
    {
        float open = 1 - cutout(t + toward * edge * n * 1.15);
        rim += open * (n <= 2);
        soft += open;
        back += 1 - cutout(t + outward * edge * n * 1.1);
    }
    float touch = lamp(p, max(_Rect.w / PX * .42, 90)), level = .55 + .75 * touch;
    float tone = dot(body.rgb, float3(.3, .59, .11));
    float3 lit = body.rgb * (.94 + .16 * touch);
    lit += body.a * (float3(1, .46, .30) * rim * (.13 + .30 * tone) + float3(.95, .20, .16) * soft * (.006 + .15 * tone)) * level * (.45 + .55 * GLOW);
    lit += body.a * float3(1, .34, .21) * back * exp(-wide * wide / 190) * (.030 + .20 * tone) * halo(outward) * GLOW;
    c += lit;
    if (_Look.x < 1) return finish(i, c * smoothstep(1, _Look.x, v.y), smoothstep(1, _Look.x, v.y));

    // 衣摆渐渐没入暗处，再漫上几缕烟，藏住立绘的裁边。
    float2 drift = noise(u / 760 + TIME * float2(.005, -.003)).rg - .5;
    float mist = _Noise.SampleLevel(sampler_Noise, u / float2(900, 420) + drift * .35 + TIME * float2(-.010, .004), 2).r;
    mist *= _Noise.SampleLevel(sampler_Noise, u / float2(480, 260) - drift * .5 + TIME * float2(-.017, .008), 1).g;
    c *= 1 - .88 * smoothstep(.80, .97, v.y);
    c += float3(.60, .085, .095) * mist * smoothstep(.74, .94, v.y) * (.35 + .65 * GLOW) * .62;
    return finish(i, c, 1);
}

// ---- 反馈 ----

// 点击处溅开的火星。_Look：进度、随机种子。
float4 burst(V i) : SV_Target
{
    float2 u = (local(i) - _Rect.zw * .5) / PX;
    float r = length(u), k = _Look.x, open = 1 - pow(1 - k, 3);
    float angle = (atan2(u.y, u.x) / 6.2831853 + .5) * 18;
    float3 c = heat(1.0 - .5 * k) * exp(-pow((r - 4 - 26 * open) / (1.1 + 1.4 * k), 2)) * (1 - k) * (1 - k) * .75;
    c += float3(1, .30, .20) * exp(-r * r / 420) * pow(1 - k, 3) * .40;
    for (int n = -1; n <= 1; n++)
    {
        float id = floor(angle) + n, wrap = id - 18 * floor(id / 18);
        float a = hash(float2(wrap, _Look.y)), b = hash(float2(_Look.y, wrap + 5.3));
        float turn = ((id + .5 + (a - .5) * .9) / 18 - .5) * 6.2831853;
        float2 dir;
        sincos(turn, dir.y, dir.x);
        float2 s = u - float2(0, 16 * k * k);
        float along = dot(s, dir), off = dot(s, float2(-dir.y, dir.x));
        float reach = (14 + 46 * b) * open, tail = 1.2 + 9 * b * (1 - k);
        float body = smoothstep(reach - tail, reach, along) * step(along, reach) + exp(-pow(along - reach, 2) / 1.4);
        c += heat(1.32 - .75 * k) * body * exp(-off * off / .55) * pow(saturate(1 - k), 1.4) * step(.24, a);
    }
    return finish(i, c * GLOW, 0);
}

// ---- 画面里的敌人 ----

// 敌人的方框。四角是烧红的铁，拐角最热，往两端冷却；中间只连一根细线，一点火光沿着它缓慢行走。
// _Look：角标的长度和粗细（像素）、温度、各个敌人不同的相位。
float4 target(V i) : SV_Target
{
    float2 q = local(i) - _Box.xy, c = min(q, _Box.zw - q), v = q / _Box.zw - .5;
    float arm = _Look.x, pen = _Look.y, hair = max(round(PX * .75), 1);
    float d = min(outside(c, float4(0, 0, arm, pen)), outside(c, float4(0, 0, pen, arm)));
    float near = max(d, 0) / PX, body = saturate(.5 - d);
    float edge = min(c.x, c.y), trace = saturate(min(edge, hair - edge) + .5);

    float spark = comet(atan2(v.x, -v.y) / TAU + _Look.w - TIME * .04);
    float flow = noise(q / PX / 150 + _Look.w * 7 + TIME * float2(.05, -.03)).r - .5;
    float along = saturate(max(c.x, c.y) / arm);
    float t = _Look.z * (lerp(1.16, .60, along) + .35 * flow) + .30 * spark * step(.3, _Look.z);
    // 中线最亮，两侧略暗，细看是一根圆条。
    float3 metal = heat(t) * lerp(.74, 1.12, saturate(-d / pen * 2));

    // 外围压一圈暗边，雪地和火光前也分得清。
    float dark = .62 * exp(-near * near / 3.2) + .30 * saturate(1 - abs(edge + .5) / (hair + 1)) * step(edge, 0);
    float3 wire = heat(_Look.z * .62 + .5 * spark) * trace * (.30 + .60 * spark);
    float3 glow = float3(1, .26, .15) * (exp(-near / 2.6) * .34 + exp(-near / 7.5) * .17) * saturate(t * 1.1) * saturate(1 - near / 13);
    glow += float3(1, .34, .18) * exp(-abs(edge) / PX / 3) * spark * .30 * saturate(1 - abs(edge) / PX / 13);

    float alpha = max(body, max(dark, trace * .45));
    return finish(i, lerp(wire, metal, body) + glow * (1 - body) * GLOW, alpha);
}

// 敌人的名牌：压暗的玻璃，左边一道烧红的铁条照亮旁边的字。_Look：铁条宽度（像素）、各个敌人不同的相位。
float4 plate(V i) : SV_Target
{
    float2 q = local(i) - _Box.xy, u = q / PX, size = _Box.zw / PX;
    float d = outside(q, float4(0, 0, _Box.zw)), body = saturate(.5 - d), y = saturate(q.y / _Box.w);
    float bar = saturate(_Look.x - q.x + .5), hair = max(round(PX * .75), 1);

    float2 w = u / 260 + _Look.y * 3;
    float2 pull = noise(w + TIME * float2(.006, -.010)).rg - .5;
    float smoke = _Noise.SampleLevel(sampler_Noise, w * 1.4 + pull * .4 + TIME * float2(-.008, .014), 1).r;
    float3 c = lerp(float3(.090, .062, .074), float3(.042, .026, .035), y);
    c += float3(.62, .10, .115) * smoke * smoke * (.05 + .16 * y) * (.45 + .55 * GLOW);
    float cast = max(q.x - _Look.x, 0) / PX;
    c += float3(1, .25, .15) * (exp(-cast / 5) * .20 + exp(-cast / 26) * .07) * GLOW;

    float2 rim = min(q, _Box.zw - q);
    float line1 = saturate(hair + .5 - min(rim.x, rim.y));
    c = lerp(c, lerp(float3(.44, .34, .35), float3(.16, .10, .12), y), line1 * .85);

    float flow = noise(float2(u.x, u.y * .6) / 90 + _Look.y * 5 + TIME * float2(.03, -.05)).r - .5;
    float3 iron = heat(lerp(.96, .66, y) + .30 * flow);
    c = lerp(c, iron, bar);

    float near = max(d, 0) / PX;
    float2 side = float2(max(max(-q.x, q.x - _Look.x), 0), max(max(-q.y, q.y - _Box.w), 0)) / PX;
    float3 glow = float3(1, .26, .15) * (exp(-length(side) / 2.4) * .30 + exp(-length(side) / 7) * .15) * saturate(1 - near / 13) * GLOW;
    float alpha = lerp(.55 * exp(-near / 3.2) * saturate(1 - near / 13), lerp(.88, 1, max(bar, line1 * .5)), body);
    return finish(i, c * body * alpha + glow * (1 - body), alpha);
}
