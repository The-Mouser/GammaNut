/** One set-up profile. Slot 0 stands for the NVIDIA defaults. */
export type Profile = {
	slot: number;
	name: string;
	/** One list of heights from 0 to 100, or three for red, green and blue. */
	curves: number[][];
};

export type State = {
	active: number;
	profiles: Profile[];
};

const straight = [0, 100];

/** Reads a STATE line from GammaNut (see src/Core/PluginProtocol.cs). Returns undefined for anything else. */
export function parseState(line: string): State | undefined {
	const [kind, version, active, ...rest] = line.split("\t");
	if (kind !== "STATE" || version !== "1" || rest.length % 3 !== 0) return undefined;

	const profiles: Profile[] = [{ slot: 0, name: "NVIDIA defaults", curves: [straight] }];
	for (let i = 0; i < rest.length; i += 3) {
		const curves = rest[i + 2].split("/").map((curve) => curve.split(",").map(Number));
		if (curves.flat().some((height) => !(height >= 0 && height <= 100))) return undefined;
		profiles.push({ slot: Number(rest[i]), name: rest[i + 1], curves });
	}
	return { active: Number(active), profiles };
}
