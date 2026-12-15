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

void vertex() {
	ropa = COLOR.rgb;
}

void fragment() {
	vec3 piel = texture(piel_tex, UV).rgb * tono;
	float tela = clamp(ropa.r + ropa.g + ropa.b, 0.0, 1.0);
	vec3 col_tela = (camisa.rgb * ropa.r + pantalon.rgb * ropa.g + zapatos.rgb * ropa.b) / max(tela, 0.001);
	// tejido sutil para que la tela no se vea plástica
	float trama = 0.96 + 0.04 * sin(UV.x * 900.0) * sin(UV.y * 900.0);
	ALBEDO = mix(piel, col_tela * trama, tela);
	ROUGHNESS = mix(0.5, mix(0.86, 0.45, ropa.b), tela);
	SPECULAR = mix(0.45, 0.3, tela);
	if (usa_normal) {
		NORMAL_MAP = mix(texture(normal_tex, UV).rgb, vec3(0.5, 0.5, 1.0), tela * 0.85);
		NORMAL_MAP_DEPTH = 0.6;
	}
}
