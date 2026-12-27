import { EventEmitter } from "node:events";
import net from "node:net";
import os from "node:os";
import { parseState, type State } from "./protocol.js";

const RETRY_MS = 2000;
// Eleven keys at 144 by 144 pixels fit easily, even when every one is a detailed picture.
const MAX_LINE = 4 * 1024 * 1024;
// Elgato asks plugins not to update a key more than ten times a second.
const UPDATE_GAP_MS = 100;

/** The connection to the GammaNut app on this PC. It keeps trying, so the two can start in any order. */
class GammaNut extends EventEmitter<{ change: [] }> {
	/** The last state GammaNut sent, or undefined while it is not running. */
	state: State | undefined;

	#socket: net.Socket | undefined;
	#gap: NodeJS.Timeout | undefined;
	#waiting = false;

	connect(path = `\\\\.\\pipe\\GammaNut-${os.userInfo().username.toLowerCase()}`): void {
		const socket = net.connect(path);
		let buffer = "";
		socket.setEncoding("utf8");
		socket.on("connect", () => (this.#socket = socket));
		socket.on("data", (text: string) => {
			buffer += text;
			const lines = buffer.split("\n");
			buffer = lines.pop() ?? "";
			if (buffer.length > MAX_LINE) return socket.destroy();
			const state = parseState(lines.at(-1) ?? "");
			if (state) this.#update(state);
		});
		// "close" always follows, and that is where the retry happens.
		socket.on("error", () => {});
		socket.on("close", () => {
			this.#socket = undefined;
			if (this.state) this.#update(undefined);
			setTimeout(() => this.connect(path), RETRY_MS);
		});
	}

	/** Returns false when GammaNut is not running. */
	send(command: "BACK" | "NEXT" | `SWITCH ${number}`): boolean {
		return this.#socket?.write(command + "\n") !== undefined;
	}

	#update(state: State | undefined): void {
		this.state = state;
		if (this.#gap) this.#waiting = true;
		else this.#announce();
	}

	/** Announces a change now, and the latest of any that follow closely once the gap is over. */
	#announce(): void {
		this.#waiting = false;
		this.#gap = setTimeout(() => {
			this.#gap = undefined;
			if (this.#waiting) this.#announce();
		}, UPDATE_GAP_MS);
		this.emit("change");
	}
}

export const gammaNut = new GammaNut();
