/** One key, as GammaNut wants it to look. Slot 0 stands for the NVIDIA defaults. */
export type Profile = {
	slot: number;
	name: string;
	/** The text on the key, or "" for none. */
	text: string;
	/** A PNG in base64, drawn by GammaNut. */
	image: string;
};

export type State = {
	active: number;
	profiles: Profile[];
};

const VERSION = "2";
const FIELDS = 4;

/** Reads a STATE line from GammaNut (see src/Core/PluginProtocol.cs). Returns undefined for anything else. */
export function parseState(line: string): State | undefined {
	const [kind, version, active, ...rest] = line.split("\t");
	if (kind !== "STATE" || version !== VERSION || rest.length % FIELDS !== 0) return undefined;

	const profiles: Profile[] = [];
	for (let i = 0; i < rest.length; i += FIELDS) {
		const [slot, name, text, image] = rest.slice(i, i + FIELDS);
		if (!/^\d+$/.test(slot) || !/^[A-Za-z0-9+/]+=*$/.test(image)) return undefined;
		profiles.push({ slot: Number(slot), name, text, image });
	}
	return { active: Number(active), profiles };
}
