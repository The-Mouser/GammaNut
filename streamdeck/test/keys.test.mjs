import assert from "node:assert/strict";
import { test } from "node:test";
import { keyTitle } from "../src/key-text.ts";
import { parseState } from "../src/protocol.ts";

test("reads the keys that GammaNut reports", () => {
	const state = parseState("STATE\t2\t2\t0\tNVIDIA defaults\tOff\tAAAA\t2\tNight raid\t\tiVBOR+/w==");
	assert.equal(state.active, 2);
	assert.deepEqual(state.profiles, [
		{ slot: 0, name: "NVIDIA defaults", text: "Off", image: "AAAA" },
		{ slot: 2, name: "Night raid", text: "", image: "iVBOR+/w==" }
	]);
});

test("ignores lines it does not know", () => {
	const lines = ["", "HELLO", "STATE\t1\t0", "STATE\t2\t1\t1\tName\tText", "STATE\t2\t1\t1\tName\tText\t", "STATE\t2\t1\t1\tName\tText\t<svg>", "STATE\t2\t1\tx\tName\tText\tAAAA"];
	for (const line of lines) assert.equal(parseState(line), undefined, line);
});

test("fits a text on two short lines", () => {
	assert.equal(keyTitle("Night raid"), "Night raid");
	assert.equal(keyTitle("Dark interior rooms and caves"), "Dark\ninterior");
	assert.equal(keyTitle("Supercalifragilistic"), "Supercalif\u2026");
	assert.equal(keyTitle(""), "");
});
