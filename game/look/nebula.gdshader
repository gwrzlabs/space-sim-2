shader_type canvas_item;
// The far sky of one system, baked once when the system loads into six faces (SkyBake), so its noise costs nothing per
// frame. Two things share every system's sky at the same directions: the home galaxy's band and a bright star
// cluster. The near nebula is the system's own part of one gas complex. Alpha carries how densely the
// sky shader scatters its stars: more along the band and in the cluster, fewer behind dust.
render_mode blend_disabled;

#include "res://look/snoise.gdshaderinc"
#include "res://look/skyface.gdshaderinc"

uniform int face_index = 0;
// The part of the face this draw covers, as offset and size in the face's 0 to 1 square, so a bake can be spread over frames.
uniform vec4 tile = vec4(0.0, 0.0, 1.0, 1.0);

// The galaxy's frame and the star cluster, the same in every system.
uniform vec3 band_axis = vec3(0.32, 0.88, 0.35);
uniform vec3 galactic_centre = vec3(1.0, 0.0, 0.0);
uniform vec3 cluster_dir = vec3(0.0, 0.0, 1.0);

// This system's nebula: world to the nebula's own frame, whose +Z is its core.
uniform mat3 neb_rot;
uniform vec3 gas0 = vec3(0.9, 0.5, 0.3);
uniform vec3 gas1 = vec3(0.8, 0.4, 0.5);
uniform vec3 gas2 = vec3(0.3, 0.5, 0.6);
// The deep colour behind the gas, so no part of the nebula's side of the sky is black.
uniform vec3 deep = vec3(0.01, 0.012, 0.03);
uniform float seed = 1.0;
uniform float gain = 1.0;
// How much of the sky the gas covers, about -0.3 (less) to 0.3 (more).
uniform float spread = 0.0;
// Broad, soft shapes at 0; billowed heads at 1.
uniform float billow = 1.0;
uniform float dust = 1.0;
// Hard black pillars in front of the gas at 1.
uniform float pillars = 0.0;
// Dust drawn across the band, hiding it, at 1.
uniform float band_dust = 0.0;
uniform float band_gain = 1.0;
// How bright the thin gas is outside the nebula's region, its two colours, and how thin its strands are: about 6 for
// fine bright threads, 2 for broad soft ones.
uniform float outskirts = 0.03;
uniform vec3 fil0 = vec3(0.9, 0.5, 0.3);
uniform vec3 fil1 = vec3(0.8, 0.4, 0.5);
uniform float strand_sharp = 6.0;
// Thin gas cut away so clouds stand apart.
uniform float contrast = 0.0;
// Emission knots of a second colour in the gas.
uniform vec3 knot_color = vec3(1.0, 0.3, 0.6);
uniform float knots = 0.0;
// The classic shapes: larger, more swirled clouds, a wide blend between gases, rims lit in the third gas, and a
// broader band with deeper rifts.
uniform bool classic = false;

float neb_density(vec3 q) {
	return sfbm(q, 7) * 0.5 + 0.5;
}

// The home galaxy seen from inside its disk: a band of unresolved stars with star clouds, a warm bulge toward the
// centre, dark lanes along the midplane and pink star-forming knots. Returns colour, and in w how bright the disk is
// for the star density.
vec4 galaxy_band(vec3 d) {
	vec3 n = normalize(band_axis);
	float sb = dot(d, n);
	float b = asin(clamp(sb, -1.0, 1.0));
	vec3 flat_d = d - n * sb;
	vec3 gc = normalize(galactic_centre - n * dot(galactic_centre, n));
	float l = atan(dot(flat_d, cross(n, gc)), dot(flat_d, gc));
	float lc = abs(l);
	float centre = exp(-lc * lc / 0.7);
	float thick = classic ? 0.055 + 0.09 * centre : 0.05 + 0.05 * centre;
	// The midplane wanders a little, so the band is not a ruled great circle.
	float bw = b - 0.02 * snoise(vec3(l * 1.3, 4.1, 0.0));
	float disk = exp(-abs(bw) / thick) * (0.22 + 0.78 * exp(-lc / 1.6));
	float clouds = sfbm(d * (classic ? 5.0 : 8.0) + vec3(11.0, 3.0, 7.0), 6);
	float fine = sfbm(d * 22.0 + vec3(5.0), 4);
	disk *= 0.45 + 1.1 * clamp(clouds + 0.55, 0.0, 1.4) + 0.25 * fine;
	// The bulge is small and far: a bright knot on the band, not a fog over the near nebula.
	float bulge = exp(-(l * l + bw * bw * 3.2) / (classic ? 0.05 : 0.012));
	// Lanes: a ragged dark river along the midplane, wider toward the centre, and rifts that branch off it.
	float lane_w = 0.012 + 0.03 * centre;
	float lane = exp(-pow((bw + 0.01 * sfbm(d * 9.0, 3)) / lane_w, 2.0));
	lane *= smoothstep(-0.25, 0.25, sfbm(d * 3.5 + vec3(2.0, 9.0, 4.0), 4));
	float rift = classic
		? smoothstep(0.02, 0.32, sfbm(d * 8.0 + vec3(31.0), 5)) * exp(-abs(bw) / (thick * 1.2))
		: smoothstep(-0.05, 0.4, sfbm(d * 3.2 + vec3(31.0), 5) + 0.15 * sfbm(d * 11.0, 3)) * exp(-abs(bw) / (thick * 1.2));
	float absorb = classic ? clamp(lane * 0.92 + rift * 0.75, 0.0, 0.97) : clamp(lane * 0.85 + rift * 0.55, 0.0, 0.92);
	absorb = mix(absorb, 0.97, band_dust * smoothstep(-0.3, 0.2, sfbm(d * 2.2 + vec3(7.0), 4) + 0.2));
	vec3 arms = mix(vec3(0.55, 0.66, 1.0), vec3(1.0, 0.86, 0.66), clamp(centre * 1.3, 0.0, 1.0));
	vec3 col = arms * disk * 0.16 + vec3(1.0, 0.78, 0.5) * bulge * (classic ? 0.7 : 0.45);
	// Star-forming regions: soft pink glows strung along the arms, a few, not a scatter.
	if (classic) {
		float pink = smoothstep(0.62, 0.8, snoise(d * 70.0) * 0.5 + 0.5) * smoothstep(0.0, 0.6, clouds + 0.3);
		col += vec3(1.0, 0.32, 0.55) * pink * exp(-abs(bw) / (thick * 0.6)) * 0.09;
	} else {
		float pink = smoothstep(0.3, 0.6, sfbm(d * 14.0 + vec3(3.0), 3)) * smoothstep(0.0, 0.6, clouds + 0.3);
		col += vec3(1.0, 0.4, 0.55) * pink * exp(-abs(bw) / (thick * 0.5)) * 0.035;
	}
	col *= 1.0 - absorb;
	return vec4(col * band_gain, (disk * 0.9 + bulge * 2.0) * (1.0 - absorb * 0.9));
}

void fragment() {
	vec2 uv = ((tile.xy + UV * tile.zw) * 2.0 - 1.0) * SKY_FACE_SPAN;
	vec3 dw = normalize(sky_face_dir(face_index, uv));
	vec3 d = normalize(neb_rot * dw);
	vec3 s = vec3(seed, seed * 0.7, seed * 1.3);

	// Where the cloud lies: a broad region with a ragged edge, leaving the far side of the sky dark.
	float region = smoothstep(-0.85, 0.6, d.z * 0.7 + spread + 0.5 * sfbm(d * 1.1 + s, 4));
	// A young cluster inside the cloud lights it, so cloud edges facing it glow.
	vec3 cl = normalize(vec3(0.28, 0.12, 1.0));
	vec3 w = vec3(sfbm(d * 1.3 + s + 3.0, 4), sfbm(d * 1.3 + s + 11.0, 4), sfbm(d * 1.3 + s + 19.0, 4));
	float swirl = classic ? 0.38 : 0.2;
	vec3 q = d * 1.7 + s + w * swirl;
	float n = neb_density(q);
	// Billows: rounded cloud heads at a middle scale, and fine grain inside them.
	float bil = 1.0 - abs(sfbm(q * 2.6 + 20.0, 5));
	float grain = sfbm(q * 9.0 + 31.0, 3);
	n = n * (0.82 + 0.28 * bil * billow) + grain * 0.03;
	vec3 tl = normalize(cl - d * dot(cl, d) + 1e-4);
	float nl = neb_density(q + tl * 0.035);
	float rim = clamp((nl - n) * 14.0, 0.0, 1.0) * billow;
	float lo = mix(0.32, 0.42, billow) + contrast;
	float hi = mix(0.95, 0.78, billow);
	float den = smoothstep(lo, hi, n) * region;
	// A narrow blend, so two gases of opposite hue meet at an edge instead of mixing to grey.
	float hue_n = sfbm(q * 0.5 + 40.0, 4) * 0.5 + 0.5;
	float hue = classic ? smoothstep(0.25, 0.75, hue_n) : smoothstep(0.42, 0.6, hue_n);
	vec3 col = mix(gas0, gas1, hue);
	// A third hue holds its own part of the cloud, so no view is a single colour.
	col = mix(col, gas2 * 0.9, smoothstep(0.55, 0.8, sfbm(q * 0.4 + 80.0, 3) * 0.5 + 0.5) * 0.7);
	float ang = acos(clamp(dot(d, cl), -1.0, 1.0));
	float near_core = exp(-ang * ang / 0.09);
	float core = exp(-ang * ang / (classic ? 0.006 : 0.01));
	// Emission, brighter toward the cluster, and the rims of cloud facing it lit.
	// Each layer takes the local gas colour, so gases of opposite hue never stack into a grey wash.
	vec3 c = classic
		? col * den * (0.42 + 1.1 * near_core) + mix(gas2, col, 0.5) * rim * den * (0.12 + 0.9 * near_core)
		: col * den * (0.42 + 0.7 * near_core) + col * rim * den * (0.12 + 0.9 * near_core);
	c += (classic ? gas2 : col) * smoothstep(0.58, 0.9, n) * region * (0.15 + near_core) * 0.7;
	// Emission knots of a second colour, small and bright.
	float kn = smoothstep(0.55, 0.85, sfbm(q * 3.1 + 55.0, 4) * 0.5 + 0.5 + 0.2 * (n - 0.5));
	c += knot_color * kn * den * knots * (0.6 + near_core);
	// The deep colour fills the region behind the gas.
	c += deep * region;

	// Dark dust lanes in front of the gas, and hard-edged pillars where asked.
	float dn = sfbm(d * 2.3 + s + 60.0 + w * (classic ? 0.35 : 0.2), 6) * 0.5 + 0.5;
	// Lanes thicken across the core, so its glow is cut by dark dust rather than read as a disc.
	float lanes = classic
		? smoothstep(0.52, 0.78, dn) * dust
		: smoothstep(0.52 - 0.14 * near_core, 0.78 - 0.1 * near_core, dn) * min(dust + near_core, 1.5);
	float pil = smoothstep(0.6, 0.64, rfbm(d * vec3(2.2, 5.5, 2.2) + s + 90.0 + w * (classic ? 0.5 : 0.3), 5) * 0.62 + 0.25 * (dn - 0.5)) * pillars;
	float absorb = clamp(max(lanes * 0.96, pil * 0.98), 0.0, 0.99) * smoothstep(0.0, 0.5, region + 0.2 * dust);

	// Two more hot cores elsewhere in the cloud, each a young star lighting its own pocket.
	for (int k = 0; k < 2; k++) {
		vec3 hc = normalize(vec3(k == 0 ? -0.55 : 0.6, k == 0 ? 0.3 : -0.35, 0.75));
		float ha = acos(clamp(dot(d, hc), -1.0, 1.0));
		float hk = exp(-ha * ha / 0.03);
		vec3 hcol = k == 0 ? gas0 : gas1;
		c += mix(hcol, vec3(1.0), 0.3) * hk * (0.1 + den * 0.8) * region + mix(hcol, vec3(1.0), 0.5) * exp(-ha * ha / 0.004) * 0.2 * region * den;
	}
	// The core: the brightest gas, glowing in the cloud's own shapes rather than as a round blob.
	float lit_gas = smoothstep(0.3, 0.75, n);
	c += classic
		? mix(gas1, vec3(1.0), 0.6) * (core * 0.45 + near_core * 0.04) * region
		: mix(gas1, vec3(1.0), 0.5) * (core * 1.6 + near_core * 0.05) * lit_gas * region;
	c += mix(gas1, gas0, hue) * 0.012 * (0.3 + region);
	// The complex's thin outskirts reach round the whole sky as filaments, not a haze: thin bright strands where a
	// warped noise crosses its middle, dark sky between them, and one brighter knot of them on the far side, so a
	// view away from the core still has a lit shape to hold it.
	float region_far = smoothstep(-0.4, 0.5, sfbm(d * 0.9 + s + 140.0, 4)) * (1.0 - region * 0.6);
	vec3 fq = d * 2.2 + s + 150.0 + w * 0.5;
	float strand = pow(1.0 - abs(sfbm(fq, 5)), strand_sharp) + 0.5 * pow(1.0 - abs(sfbm(fq * 2.3 + 7.0, 4)), strand_sharp + 2.0);
	float fa = acos(clamp(dot(d, normalize(vec3(-0.35, 0.25, -0.9))), -1.0, 1.0));
	float knot = exp(-fa * fa / 0.12);
	// Bright clumps of strands here and there, so each part of the sky has its own lit shape.
	float clump_n = sfbm(d * 1.4 + s + 170.0, 3);
	float clump = smoothstep(0.0, 0.6, clump_n);
	// The densest clumps glow at their hearts, so every view has a bright core to lead the eye.
	c += mix(fil1, vec3(1.0), 0.5) * smoothstep(0.55, 0.85, clump_n) * strand * region_far * outskirts * 4.0;
	c += mix(fil0, fil1, hue) * region_far * (strand * (0.6 + 5.0 * clump + 4.0 * knot) + (clump * 0.15 + knot * 0.25)) * outskirts;
	c += mix(fil1, vec3(1.0), 0.6) * exp(-fa * fa / 0.004) * outskirts * 0.8;
	c *= gain;

	// The band and the cluster sit behind the nebula's dust.
	vec4 band = galaxy_band(dw);
	vec3 bright = band.rgb;
	float ca = acos(clamp(dot(dw, normalize(cluster_dir)), -1.0, 1.0));
	float cluster = exp(-ca * ca / 0.0009);
	bright += vec3(0.75, 0.85, 1.0) * (cluster * 0.16 + exp(-ca * ca / 0.006) * 0.025);
	vec3 total = (bright + c) * (1.0 - absorb) + vec3(0.0006, 0.0008, 0.0016);

	// Stars crowd into the core's cluster as well as the far one.
	float stars = (0.3 + band.a * 0.8 + den * 0.5 + cluster * 14.0 + (near_core * 1.5 + core * 9.0) * region) * (1.0 - absorb * 0.92);
	COLOR = vec4(max(total, vec3(0.0)), stars);
}
