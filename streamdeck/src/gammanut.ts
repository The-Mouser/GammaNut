import { EventEmitter } from "node:events";
import net from "node:net";
import os from "node:os";
import { parseState, type State } from "./protocol.js";

const RETRY_MS = 2000;
const MAX_LINE = 16 * 1024;

/** The connection to the GammaNut app on this PC. It keeps trying, so the two can start in any order. */
class GammaNut extends EventEmitter<{ change: [] }> {
	/** The last state GammaNut sent, or undefined while it is not running. */
	state: State | undefined;

	#socket: net.Socket | undefined;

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
		this.emit("change");
	}
}

export const gammaNut = new GammaNut();
