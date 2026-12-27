// AMD FidelityFX Super Resolution 1.0 (FSR 1) - GLSL adaptation for mpv gpu-next / libplacebo
// Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software
// and associated documentation files (the "Software"), to deal in the Software without restriction,
// including without limitation the rights to use, copy, modify, merge, publish, distribute,
// sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
//
// Activates ONLY when upscaling (OUTPUT.w > LUMA.w && OUTPUT.h > LUMA.h).

//!DESC Reyvu FSR1 EASU
//!HOOK LUMA
//!BIND HOOKED
//!WIDTH OUTPUT.w
//!HEIGHT OUTPUT.h
//!WHEN OUTPUT.w LUMA.w > OUTPUT.h LUMA.h > *

float easu_len(vec2 v) { return sqrt(max(dot(v, v), 1e-6)); }

vec4 hook() {
    vec2 invSize = HOOKED_pt;
    vec2 pp = HOOKED_pos * HOOKED_size - 0.5;
    vec2 fp = floor(pp);
    pp -= fp;

    vec2 base = (fp + 0.5) * invSize;
    float b = HOOKED_tex(base + vec2( 0.0, -1.0) * invSize).x;
    float c = HOOKED_tex(base + vec2( 1.0, -1.0) * invSize).x;
    float e = HOOKED_tex(base + vec2(-1.0,  0.0) * invSize).x;
    float f = HOOKED_tex(base + vec2( 0.0,  0.0) * invSize).x;
    float g = HOOKED_tex(base + vec2( 1.0,  0.0) * invSize).x;
    float h = HOOKED_tex(base + vec2( 2.0,  0.0) * invSize).x;
    float i = HOOKED_tex(base + vec2(-1.0,  1.0) * invSize).x;
    float j = HOOKED_tex(base + vec2( 0.0,  1.0) * invSize).x;
    float k = HOOKED_tex(base + vec2( 1.0,  1.0) * invSize).x;
    float l = HOOKED_tex(base + vec2( 2.0,  1.0) * invSize).x;
    float n = HOOKED_tex(base + vec2( 0.0,  2.0) * invSize).x;
    float o = HOOKED_tex(base + vec2( 1.0,  2.0) * invSize).x;

    // Accumulate gradient direction and length across 2x2 neighborhood
    vec2 dir = vec2(0.0);
    float len = 0.0;

    float w00 = (1.0 - pp.x) * (1.0 - pp.y);
    float dc0 = g - e, db0 = j - b;
    float len0 = max(abs(g - f), abs(f - e)) + max(abs(j - f), abs(f - b));
    float d0x = g - e, d0y = j - b;
    dir += vec2(d0x, d0y) * (w00 * max(1.0 - abs(abs(g - f) - abs(f - e)), 0.0));
    len += len0 * w00;

    float w10 = pp.x * (1.0 - pp.y);
    float d1x = h - f, d1y = k - c;
    dir += vec2(d1x, d1y) * (w10 * max(1.0 - abs(abs(h - g) - abs(g - f)), 0.0));
    len += (max(abs(h - g), abs(g - f)) + max(abs(k - g), abs(g - c))) * w10;

    float w01 = (1.0 - pp.x) * pp.y;
    float d2x = k - i, d2y = n - f;
    dir += vec2(d2x, d2y) * (w01 * max(1.0 - abs(abs(k - j) - abs(j - i)), 0.0));
    len += (max(abs(k - j), abs(j - i)) + max(abs(n - j), abs(j - f))) * w01;

    float w11 = pp.x * pp.y;
    float d3x = l - j, d3y = o - g;
    dir += vec2(d3x, d3y) * (w11 * max(1.0 - abs(abs(l - k) - abs(k - j)), 0.0));
    len += (max(abs(l - k), abs(k - j)) + max(abs(o - k), abs(k - g))) * w11;

    float dirLen = dot(dir, dir);
    if (dirLen < 1e-6) {
        dir = vec2(1.0, 0.0);
    } else {
        dir *= inversesqrt(dirLen);
    }

    float stretch = 1.0 / max(abs(dir.x), abs(dir.y));
    float anisotropy = clamp(len * 2.0, 0.0, 1.0);
    vec2 scale = mix(vec2(1.0), vec2(1.0 + 0.5 * (stretch - 1.0), 1.0 / max(stretch, 1.0)), anisotropy);

    float min4 = min(min(f, g), min(j, k));
    float max4 = max(max(f, g), max(j, k));

    float sum = 0.0;
    float wsum = 0.0;
    vec2 offs[12];
    offs[0]  = vec2( 0.0, -1.0); offs[1]  = vec2( 1.0, -1.0);
    offs[2]  = vec2(-1.0,  0.0); offs[3]  = vec2( 0.0,  0.0);
    offs[4]  = vec2( 1.0,  0.0); offs[5]  = vec2( 2.0,  0.0);
    offs[6]  = vec2(-1.0,  1.0); offs[7]  = vec2( 0.0,  1.0);
    offs[8]  = vec2( 1.0,  1.0); offs[9]  = vec2( 2.0,  1.0);
    offs[10] = vec2( 0.0,  2.0); offs[11] = vec2( 1.0,  2.0);

    float vals[12];
    vals[0] = b; vals[1] = c; vals[2] = e; vals[3] = f; vals[4] = g; vals[5] = h;
    vals[6] = i; vals[7] = j; vals[8] = k; vals[9] = l; vals[10] = n; vals[11] = o;

    for (int idx = 0; idx < 12; idx++) {
        vec2 d = offs[idx] - pp;
        vec2 rot = vec2(dot(d, dir), dot(d, vec2(-dir.y, dir.x))) * scale;
        float dist2 = min(dot(rot, rot), 4.0);
        // Lanczos-like positive/negative lobe window
        float w = (0.4 * dist2 - 1.0);
        w = w * w * (0.25 * (2.0 * 0.4 - 1.0) * dist2 - 1.0);
        w = clamp(w, -0.18, 1.0);
        sum += vals[idx] * w;
        wsum += w;
    }

    float outVal = wsum > 1e-6 ? sum / wsum : f;
    outVal = clamp(outVal, min4, max4);
    return vec4(outVal, 0.0, 0.0, 1.0);
}

//!DESC Reyvu FSR1 RCAS
//!HOOK POSTKERNEL
//!BIND HOOKED
//!WHEN OUTPUT.w LUMA.w > OUTPUT.h LUMA.h > *

float rcas_luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

vec4 hook() {
    vec2 pt = HOOKED_pt;
    vec4 center = HOOKED_tex(HOOKED_pos);
    vec3 n = HOOKED_tex(HOOKED_pos + vec2( 0.0, -pt.y)).rgb;
    vec3 s = HOOKED_tex(HOOKED_pos + vec2( 0.0,  pt.y)).rgb;
    vec3 e = HOOKED_tex(HOOKED_pos + vec2( pt.x,  0.0)).rgb;
    vec3 w = HOOKED_tex(HOOKED_pos + vec2(-pt.x,  0.0)).rgb;

    float bL = rcas_luma(n), dL = rcas_luma(w), eL = rcas_luma(center.rgb), fL = rcas_luma(e), hL = rcas_luma(s);
    float minL = min(min(bL, hL), min(dL, min(fL, eL)));
    float maxL = max(max(bL, hL), max(dL, max(fL, eL)));

    float hitMin = min(minL, eL) / max(4.0 * maxL, 1e-5);
    float hitMax = (1.0 - max(maxL, eL)) / max(4.0 * minL - 4.0, -1e-5);
    float lobe = max(-hitMin, -hitMax);
    const float sharpness = 0.28; // gentle sharpening to avoid amplifying IPTV block noise
    float weight = max(lobe, -0.1875) * sharpness;
    vec3 res = (center.rgb + weight * (n + s + e + w)) / (1.0 + 4.0 * weight);
    vec3 mn = min(center.rgb, min(min(n, s), min(e, w)));
    vec3 mx = max(center.rgb, max(max(n, s), max(e, w)));
    return vec4(clamp(res, mn, mx), center.a);
}
