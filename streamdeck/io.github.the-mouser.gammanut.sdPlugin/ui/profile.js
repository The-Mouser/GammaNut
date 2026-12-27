// The key's settings panel: one list of the profiles that are set up in GammaNut.
"use strict";

window.connectElgatoStreamDeckSocket = (port, uuid, registerEvent, info, actionInfo) => {
	const { action, context, payload } = JSON.parse(actionInfo);
	const select = document.getElementById("profile");
	const note = document.getElementById("note");
	let slot = payload.settings.slot;

	const socket = new WebSocket(`ws://127.0.0.1:${port}`);
	const send = (message) => socket.send(JSON.stringify(message));

	socket.addEventListener("open", () => {
		send({ event: registerEvent, uuid });
		send({ event: "sendToPlugin", action, context: uuid, payload: "profiles" });
	});

	socket.addEventListener("message", ({ data }) => {
		const message = JSON.parse(data);
		if (message.event === "sendToPropertyInspector") show(message.payload);
	});

	select.addEventListener("change", () => {
		slot = Number(select.value);
		send({ event: "setSettings", context: uuid, payload: { slot } });
	});

	function show({ running, profiles }) {
		select.replaceChildren();
		select.disabled = !running;
		note.textContent = running ? "Press the key again to switch back." : "Start GammaNut on this PC to choose a profile.";
		if (!running) return;
		if (slot === undefined) select.add(new Option("Choose a profile", "", true, true));
		else if (!profiles.some((p) => p.slot === slot)) select.add(new Option("Deleted profile", "", true, true));
		for (const p of profiles) select.add(new Option(p.name, p.slot, false, p.slot === slot));
	}
};
