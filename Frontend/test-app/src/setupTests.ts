import * as matchers from '@testing-library/jest-dom/matchers';
import { expect } from 'vitest';

expect.extend(matchers as any);
class MockResizeObserver {
	observe() { /* no-op */ }
	unobserve() { /* no-op */ }
	disconnect() { /* no-op */ }
}

(globalThis as any).ResizeObserver = (globalThis as any).ResizeObserver || MockResizeObserver;

if (!(globalThis as any).WebSocket) {
	class MockWebSocket {
		close() {}
		addEventListener() {}
		removeEventListener() {}
		send() {}
	}
	(globalThis as any).WebSocket = MockWebSocket as any;
}
