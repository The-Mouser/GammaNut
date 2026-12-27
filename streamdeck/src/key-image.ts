import type { Profile } from "./protocol.js";

const GREEN = "#76b900";
const CHANNELS = ["#f05454", "#60d060", "#6096ff"];

// The curve sits in the upper part of the key and leaves the bottom for the title.
const LEFT = 36;
const TOP = 18;
const SIZE = 72;

/** Draws a key: the profile's curve, with a green frame while it is active and grey while GammaNut is off. */
export function keyImage(profile: Profile | undefined, active: boolean, running: boolean): string {
	const lines = (profile?.curves ?? []).map((curve, i, all) => {
		const points = curve
			.map((height, x) => `${LEFT + (SIZE * x) / (curve.length - 1)},${TOP + SIZE - (SIZE * height) / 100}`)
			.join(" ");
		const color = !running ? "#707070" : all.length === 1 ? GREEN : CHANNELS[i];
		return `<polyline points="${points}" fill="none" stroke="${color}" stroke-width="7" stroke-linecap="round" stroke-linejoin="round"/>`;
	});
	const frame = active
		? `<rect x="4" y="4" width="136" height="136" rx="16" fill="none" stroke="${GREEN}" stroke-width="8"/>`
		: "";
	const svg =
		`<svg xmlns="http://www.w3.org/2000/svg" width="144" height="144" viewBox="0 0 144 144">` +
		`<rect width="144" height="144" fill="${active ? "#24300f" : "#181818"}"/>` +
		`<line x1="${LEFT}" y1="${TOP + SIZE}" x2="${LEFT + SIZE}" y2="${TOP}" stroke="#4a4a4a" stroke-width="3"/>` +
		lines.join("") +
		frame +
		`</svg>`;
	return `data:image/svg+xml,${encodeURIComponent(svg)}`;
}

/** Breaks a name into at most two short lines, because a key title does not wrap by itself. */
export function keyTitle(name: string): string {
	const width = 11;
	const lines = [""];
	for (const word of name.split(" ")) {
		const last = lines[lines.length - 1];
		if (last && last.length + 1 + word.length > width) lines.push(word);
		else lines[lines.length - 1] = last ? `${last} ${word}` : word;
	}
	return lines
		.slice(0, 2)
		.map((line) => (line.length > width ? line.slice(0, width - 1) + "\u2026" : line))
		.join("\n");
}
