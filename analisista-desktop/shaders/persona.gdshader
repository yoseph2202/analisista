// Piel + ropa pintada por huesos (igual que el juego HTML): el canal COLOR del vértice dice
// cuánto es camisa (r), pantalón (g) y zapatos (b). Así un cuerpo base sin ropa se ve vestido.
shader_type spatial;

uniform sampler2D piel_tex : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform bool usa_normal = true;
uniform vec3 tono = vec3(1.0);
uniform vec4 camisa : source_color = vec4(0.55, 0.18, 0.31, 1.0);
uniform vec4 pantalon : source_color = vec4(0.14, 0.15, 0.18, 1.0);
uniform vec4 zapatos : source_color = vec4(0.08, 0.08, 0.08, 1.0);

varying vec3 ropa;

uniform float holgura_camisa = 0.009;   // la tela se separa un poco del cuerpo
uniform float holgura_pantalon = 0.007;
uniform float pie_adentro = 0.014;      // el pie se mete dentro del zapato (que es geometría aparte)

varying float alto_mundo;

void vertex() {
	ropa = COLOR.rgb;
	VERTEX += NORMAL * (holgura_camisa * ropa.r + holgura_pantalon * ropa.g - pie_adentro * ropa.b);
	alto_mundo = VERTEX.y;
}

void fragment() {
	vec3 piel = texture(piel_tex, UV).rgb * tono;
	float tela = clamp(ropa.r + ropa.g + ropa.b, 0.0, 1.0);
	vec3 col_tela = (camisa.rgb * ropa.r + pantalon.rgb * ropa.g + zapatos.rgb * ropa.b) / max(tela, 0.001);
	// tejido sutil para que la tela no se vea plástica
	float trama = 0.96 + 0.04 * sin(UV.x * 900.0) * sin(UV.y * 900.0);
	// bordes: cuello, puños, basta y cinturón se ven donde la ropa termina o cambia
	float borde_camisa = smoothstep(0.25, 0.45, ropa.r) * (1.0 - smoothstep(0.55, 0.8, ropa.r));
	float cinturon = smoothstep(0.2, 0.45, ropa.g) * smoothstep(0.2, 0.45, ropa.r) * (1.0 - smoothstep(0.6, 0.85, ropa.r));
	vec3 tela_final = col_tela * trama * (1.0 - 0.18 * borde_camisa);
	tela_final = mix(tela_final, vec3(0.07, 0.06, 0.055), clamp(cinturon * 2.2, 0.0, 1.0));
	ALBEDO = mix(piel, tela_final, tela);
	ROUGHNESS = mix(0.5, mix(0.86, 0.45, ropa.b), tela);
	SPECULAR = mix(0.45, 0.3, tela);
	if (usa_normal) {
		// sobre la tela no se ve el relieve de los músculos
		NORMAL_MAP = mix(texture(normal_tex, UV).rgb, vec3(0.5, 0.5, 1.0), tela);
		NORMAL_MAP_DEPTH = 0.6;
	}
}
