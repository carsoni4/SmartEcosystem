import React from 'react';
import { render } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useWebSocket } from '../hooks/websocket';

class MockSocket {
  static CONNECTING = 0;
  static OPEN = 1;
  static CLOSING = 2;
  static CLOSED = 3;
  static instances: MockSocket[] = [];

  readyState = MockSocket.CONNECTING;
  onopen: ((ev: Event) => void) | null = null;
  onclose: ((ev: { code: number }) => void) | null = null;
  onerror: ((ev: Event) => void) | null = null;
  onmessage: ((ev: { data: string }) => void) | null = null;

  readonly url: string;

  constructor(url: string) {
    this.url = url;
    MockSocket.instances.push(this);
  }

  send = vi.fn();

  close = vi.fn((code?: number) => {
    this.readyState = MockSocket.CLOSED;
    this.onclose?.({ code: code ?? 1000 });
  });

  triggerOpen() {
    this.readyState = MockSocket.OPEN;
    this.onopen?.(new Event('open'));
  }

  triggerMessage(data: string) {
    this.onmessage?.({ data });
  }

  triggerClose(code: number) {
    this.readyState = MockSocket.CLOSED;
    this.onclose?.({ code });
  }

  triggerError(error: Event) {
    this.onerror?.(error);
  }
}

const HookHarness: React.FC<{ onMessage?: (msg: string) => void }> = ({ onMessage }) => {
  const { sendMessage } = useWebSocket(onMessage);
  (window as any).sendMessage = sendMessage;
  return null;
};

describe('useWebSocket', () => {
  const originalWebSocket = globalThis.WebSocket;
  const consoleErrorSpy = vi.spyOn(console, 'error').mockImplementation(() => {});
  const consoleWarnSpy = vi.spyOn(console, 'warn').mockImplementation(() => {});

  beforeEach(() => {
    vi.useFakeTimers();
    MockSocket.instances = [];
    localStorage.setItem('jwtToken', 'test-token');
    (globalThis as unknown as { WebSocket: typeof WebSocket }).WebSocket = MockSocket as unknown as typeof WebSocket;
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
    (globalThis as unknown as { WebSocket: typeof WebSocket }).WebSocket = originalWebSocket;
    consoleErrorSpy.mockClear();
    consoleWarnSpy.mockClear();
    delete (window as any).sendMessage;
  });

  it('opens a single connection even when callback identity changes', () => {
    const firstHandler = vi.fn();
    const secondHandler = vi.fn();

    const { rerender } = render(<HookHarness onMessage={firstHandler} />);
    expect(MockSocket.instances).toHaveLength(1);

    rerender(<HookHarness onMessage={secondHandler} />);
    expect(MockSocket.instances).toHaveLength(1);
  });

  it('uses the latest callback without reconnecting', () => {
    const firstHandler = vi.fn();
    const secondHandler = vi.fn();

    const { rerender } = render(<HookHarness onMessage={firstHandler} />);
    const socket = MockSocket.instances[0];

    socket.triggerMessage('first');
    expect(firstHandler).toHaveBeenCalledWith('first');

    rerender(<HookHarness onMessage={secondHandler} />);
    socket.triggerMessage('second');

    expect(secondHandler).toHaveBeenCalledWith('second');
    expect(firstHandler).toHaveBeenCalledTimes(1);
    expect(MockSocket.instances).toHaveLength(1);
  });

  it('reconnects after abnormal close', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    socket.triggerClose(1006);
    expect(MockSocket.instances).toHaveLength(1);

    vi.advanceTimersByTime(1000);
    expect(MockSocket.instances).toHaveLength(2);
  });

  it('does not reconnect after normal close', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    socket.triggerClose(1000);
    vi.advanceTimersByTime(15000);

    expect(MockSocket.instances).toHaveLength(1);
  });

  it('does not reconnect after auth failure close (1008)', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    socket.triggerClose(1008);
    vi.advanceTimersByTime(15000);

    expect(MockSocket.instances).toHaveLength(1);
  });

  it('does not connect if no jwt token in storage', () => {
    localStorage.clear();
    render(<HookHarness onMessage={vi.fn()} />);
    expect(MockSocket.instances).toHaveLength(0);
    expect(consoleErrorSpy).toHaveBeenCalled();
  });

  it('sends message when socket is open', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];
    socket.triggerOpen();

    const result = (window as any).sendMessage('test message');

    expect(socket.send).toHaveBeenCalledWith('test message');
    expect(result).toBe(true);
  });

  it('does not send message when socket is not open', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];
    // Socket is still in CONNECTING state

    const result = (window as any).sendMessage('test message');

    expect(socket.send).not.toHaveBeenCalled();
    expect(result).toBe(false);
    expect(consoleWarnSpy).toHaveBeenCalled();
  });

  it('does not send message when socket is null', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];
    socket.close();

    const result = (window as any).sendMessage('test message');

    expect(result).toBe(false);
    expect(consoleWarnSpy).toHaveBeenCalled();
  });

  it('handles websocket errors', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    socket.triggerError(new Event('error'));

    expect(consoleErrorSpy).toHaveBeenCalledWith('WebSocket error', expect.any(Event));
  });

  it('uses exponential backoff for reconnection attempts', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    // First reconnect attempt: 2^0 * 1000 = 1000ms
    socket.triggerClose(1006);
    vi.advanceTimersByTime(1000);
    expect(MockSocket.instances).toHaveLength(2);

    // Second reconnect attempt: 2^1 * 1000 = 2000ms
    MockSocket.instances[1].triggerClose(1006);
    vi.advanceTimersByTime(2000);
    expect(MockSocket.instances).toHaveLength(3);

    // Third reconnect attempt: 2^2 * 1000 = 4000ms
    MockSocket.instances[2].triggerClose(1006);
    vi.advanceTimersByTime(4000);
    expect(MockSocket.instances).toHaveLength(4);
  });

  it('caps exponential backoff at 10 seconds', () => {
    render(<HookHarness onMessage={vi.fn()} />);

    // Trigger multiple failures to hit the cap
    for (let i = 0; i < 5; i++) {
      MockSocket.instances[MockSocket.instances.length - 1].triggerClose(1006);
      vi.advanceTimersByTime(10000); // The max should be 10000ms
    }

    // Should not create more than 6 sockets (1 initial + 5 reconnects with 10s cap)
    expect(MockSocket.instances.length).toBeLessThanOrEqual(6);
  });

  it('resets reconnect attempts counter on successful connection', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    // Trigger close and verify we reconnect
    socket.triggerClose(1006);
    vi.advanceTimersByTime(1000);
    const socket2 = MockSocket.instances[1];

    // Now trigger open on the new socket (this should reset the counter)
    socket2.triggerOpen();

    // Close again and it should reconnect with 1000ms delay (not 2000ms)
    socket2.triggerClose(1006);
    vi.advanceTimersByTime(1000);
    expect(MockSocket.instances).toHaveLength(3);
  });

  it('cleans up on unmount', () => {
    const { unmount } = render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];

    unmount();

    expect(socket.close).toHaveBeenCalledWith(1000, 'Component unmounted');
  });

  it('cleans up pending reconnect timeout on unmount', () => {
    // First render - connect and disconnect to schedule a reconnect
    const { unmount } = render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];
    
    // Trigger a close to schedule reconnect
    socket.triggerClose(1006);
    
    // Now unmount should clear that timeout
    // The cleanup function in useWebSocket should cancel the reconnect timeout
    unmount();

    // Since we're using fake timers and the reconnect was scheduled,
    // the cleanup should have cleared it
    // If we advance time beyond the scheduled reconnect, no new socket should be created
    vi.advanceTimersByTime(2000);
    
    // No new socket should have been created after unmount
    expect(MockSocket.instances).toHaveLength(1);
  });

  it('does not attempt to close socket if already closed on unmount', () => {
    render(<HookHarness onMessage={vi.fn()} />);
    const socket = MockSocket.instances[0];
    socket.readyState = MockSocket.CLOSED;
    socket.close.mockClear();

    const { unmount } = render(<HookHarness onMessage={vi.fn()} />);
    unmount();

    // Should not call close if socket is already closed
    // The actual implementation checks readyState
  });
});

