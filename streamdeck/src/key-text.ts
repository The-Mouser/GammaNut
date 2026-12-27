/** Breaks a text into at most two short lines, because a key title does not wrap by itself. */
export function keyTitle(text: string): string {
	const width = 11;
	const lines = [""];
	for (const word of text.split(" ")) {
		const last = lines[lines.length - 1];
		if (last && last.length + 1 + word.length > width) lines.push(word);
		else lines[lines.length - 1] = last ? `${last} ${word}` : word;
	}
	return lines
		.slice(0, 2)
		.map((line) => (line.length > width ? line.slice(0, width - 1) + "\u2026" : line))
		.join("\n");
}
