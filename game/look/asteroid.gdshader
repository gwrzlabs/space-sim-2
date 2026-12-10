shader_type spatial;
// Asteroid rock: dark (albedo 0.06 to 0.18), so sunlit faces stand against near-black shadow sides. Ore shows from a
// few hundred metres: ferrite as rusty faces with metal glints, rime as blue-white ice in the fractures, cindrite as
// ember seams that bloom. Far rocks fade toward the sky's colour, so depth reads.
render_mode cull_back;

#include "res://look/noise.gdshaderinc"

// 0 ferrite, 1 rime, 2 cindrite (ores.json).
uniform int ore = 0;
// A CC0 rock scan, sampled on three axes: its tone at two scales, so it never shows a repeat, breaks up the albedo, and its normal gives the fine relief.
uniform sampler2D rock_color : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform float rock_m = 9.0;
uniform float albedo = 0.11;
uniform vec3 tint : source_color = vec3(0.55, 0.48, 0.42);
uniform vec3 ore_color : source_color = vec3(0.5, 0.22, 0.1);
uniform vec3 glow : source_color = vec3(1.0, 0.3, 0.1);
uniform vec3 haze : source_color = vec3(0.02, 0.015, 0.012);
uniform float haze_far = 9000.0;
// The sky's light caught at the rock's edge, so a shadowed side still shows its outline.
uniform vec3 rim_color : source_color = vec3(0.05, 0.04, 0.035);
// 1 when the asteroid has no ore left: it reads grey and spent.
instance uniform float spent = 0.0;

varying vec3 obj;
varying float fracture;
varying vec3 world_pos;
varying vec3 pos_m;
varying vec3 ax;
varying vec3 ay;
varying vec3 az;

void vertex() {
	obj = VERTEX;
	pos_m = VERTEX * length(MODEL_MATRIX[0].xyz);
	ax = (MODELVIEW_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz;
	ay = (MODELVIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	az = (MODELVIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz;
	fracture = COLOR.a;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float fbm3(vec3 p) {
	return value_noise(p) * 0.5 + value_noise(p * 2.1) * 0.3 + value_noise(p * 4.3) * 0.2;
}

vec3 tri_normal(vec3 p, vec3 n, vec3 w) {
	vec3 tx = texture(rock_normal, p.yz).xyz * 2.0 - 1.0;
	vec3 ty = texture(rock_normal, p.xz).xyz * 2.0 - 1.0;
	vec3 tz = texture(rock_normal, p.xy).xyz * 2.0 - 1.0;
	vec3 nx = vec3(tx.xy + n.zy, abs(tx.z) * n.x);
	vec3 ny = vec3(ty.xy + n.xz, abs(ty.z) * n.y);
	vec3 nz = vec3(tz.xy + n.xy, abs(tz.z) * n.z);
	return normalize(nx.zyx * w.x + ny.xzy * w.y + nz.xyz * w.z);
}

float tri_tone(vec3 p, vec3 w) {
	vec3 c = texture(rock_color, p.yz).rgb * w.x + texture(rock_color, p.xz).rgb * w.y + texture(rock_color, p.xy).rgb * w.z;
	return dot(c, vec3(0.3, 0.59, 0.11));
}

void fragment() {
	// The object-space normal, from the view-space one the mesh gives.
	vec3 vn = normalize(NORMAL);
	mat3 to_view = mat3(normalize(ax), normalize(ay), normalize(az));
	vec3 n0 = normalize(transpose(to_view) * vn);
	vec3 w3 = pow(abs(n0), vec3(4.0));
	w3 /= w3.x + w3.y + w3.z;
	vec3 tp = pos_m / rock_m;
	// The scan's mean tone is about 0.012 in linear light; it modulates the albedo around 1.
	float scan = tri_tone(tp, w3) / 0.012 * 0.6 + tri_tone(tp * 0.23 + 0.37, w3) / 0.012 * 0.4;
	vec3 nb = tri_normal(tp, n0, w3);
	vec3 p = obj * 6.0;
	float grit = fbm3(p);
	float fine = value_noise(p * 9.0);
	float big = fbm3(obj * 1.3 + 7.0);
	vec3 base = tint * albedo * (0.75 + 0.35 * grit + 0.1 * fine) * (0.85 + 0.3 * big) * clamp(scan, 0.35, 2.2);
	float rough = 0.9;
	float metal = 0.0;
	vec3 emit = vec3(0.0);
	float seam = smoothstep(0.25, 0.75, fracture);
	float amount = 1.0 - spent;
	if (ore == 0) {
		// Ferrite: rust stains over whole faces, bare metal catching the sun where the rock has flaked.
		float rust = smoothstep(0.5, 0.7, big + 0.2 * grit) * amount;
		base = mix(base, ore_color * (0.12 + 0.1 * grit), rust * 0.7);
		// Small flakes only, half-metal and rough enough that their glint never clips to white.
		float flake = smoothstep(0.84, 0.9, value_noise(p * 5.0)) * rust;
		metal = flake * 0.6;
		rough = mix(rough, 0.5, flake);
		base = mix(base, vec3(0.3, 0.27, 0.24), flake);
	} else if (ore == 1) {
		// Rime: blue-white ice packed in the fractures and along a few of the creases where facets meet, and fresh pale
		// rock where faces have chipped beside them.
		// Ice is held near 40% albedo, with the scan's grain in it, so a sunlit vein reads blue-white without clipping.
		float crease = smoothstep(0.5, 1.4, length(fwidth(n0)) / max(length(fwidth(pos_m)), 1e-4) * rock_m * 0.08) * smoothstep(0.45, 0.6, big);
		float ice = max(seam, crease) * amount;
		float chip = smoothstep(0.62, 0.7, fbm3(obj * 3.0 + 9.0)) * (1.0 - ice);
		base = mix(base, base * 1.8 + 0.02, chip);
		base = mix(base, ore_color * 0.42 * (0.7 + 0.3 * fine) * clamp(0.6 + 0.4 * scan, 0.5, 1.3), ice);
		rough = mix(rough, 0.3, ice);
	} else {
		// Cindrite: grey-brown rock with thin ember fissures, only at the floor of its own fractures and only along
		// part of each, so the rock reads as rock and the glow as cracks in it.
		float ember = smoothstep(0.75, 0.95, fracture) * smoothstep(0.4, 0.65, fbm3(obj * 3.0 + 5.0)) * amount;
		emit = glow * ember * (1.6 + 1.0 * value_noise(p * 2.0 + TIME * 0.3));
		base = mix(base, vec3(0.04, 0.02, 0.015), ember);
	}
	float grey = dot(base, vec3(0.3, 0.59, 0.11));
	base = mix(base, vec3(grey * 0.8), spent);
	float dist = length(world_pos - CAMERA_POSITION_WORLD);
	float fog = smoothstep(haze_far * 0.25, haze_far, dist);
	ALBEDO = base * (1.0 - fog);
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.3;
	NORMAL = normalize(to_view * nb);
	float rim = pow(clamp(1.0 - dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
	EMISSION = emit * (1.0 - fog * 0.7) + haze * fog + rim_color * rim * (1.0 - fog);
}
