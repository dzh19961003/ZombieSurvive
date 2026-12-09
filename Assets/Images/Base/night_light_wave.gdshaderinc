float night_light_wave(float time, float phase) {
	return 0.035 * sin(time * 4.9 + phase)
		+ 0.019 * sin(time * 8.3 + phase * 1.62)
		+ 0.013 * sin(time * 2.31 + phase * 0.73)
		+ 0.007 * sin(time * 13.7 + phase * 2.08);
}
