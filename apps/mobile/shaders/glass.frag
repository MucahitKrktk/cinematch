#version 460 core
#include <flutter/runtime_effect.glsl>
precision highp float;

// Clear glass over the backdrop (see GlassSurface): the middle passes the picture through with a slight blur, the
// rim bends it inwards the way a thick lens edge does, and colour is lifted a little.
uniform vec2 uSize;    // backdrop size, set by the engine
uniform vec2 uOrigin;  // top-left of the capsule, in backdrop pixels
uniform vec2 uExtent;  // its width and height
uniform float uBezel;  // width of the bending rim
uniform float uBend;   // how far the outermost pixel reaches inwards
uniform float uBlur;   // blur radius
uniform float uDim;    // 0..1 towards black, so white labels stay readable over bright pictures
uniform sampler2D uTexture;

out vec4 fragColor;

vec3 read(vec2 p) {
  vec2 uv = clamp(p / uSize, vec2(0.0), vec2(1.0));
#ifdef IMPELLER_TARGET_OPENGLES
  uv.y = 1.0 - uv.y;
#endif
  return texture(uTexture, uv).rgb;
}

void main() {
  vec2 p = FlutterFragCoord().xy;
  float r = min(uExtent.x, uExtent.y) * 0.5;
  vec2 lo = uOrigin + r;
  vec2 hi = uOrigin + uExtent - r;
  vec2 d = p - clamp(p, lo, max(lo, hi));
  float dist = length(d);
  vec2 n = dist > 0.001 ? d / dist : vec2(0.0);
  float q = clamp(1.0 - (r - dist) / uBezel, 0.0, 1.0);
  float lens = 1.0 - sqrt(max(0.0, 1.0 - q * q));
  vec2 at = p - n * lens * uBend;

  vec3 sum = read(at);
  float total = 1.0;
  for (int i = 1; i <= 18; i++) {
    float f = float(i);
    float radius = uBlur * sqrt(f / 18.0);
    float angle = f * 2.39996;
    float w = 1.0 - 0.5 * f / 18.0;
    sum += read(at + vec2(cos(angle), sin(angle)) * radius) * w;
    total += w;
  }
  vec3 c = sum / total;
  float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
  c = clamp(mix(vec3(l), c, 1.35), 0.0, 1.0) * (1.0 - uDim);
  fragColor = vec4(c, 1.0);
}
