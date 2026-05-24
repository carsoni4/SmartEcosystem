import { useCallback, useEffect, useRef } from 'react';

export function useWebSocket(onMessage?: (msg: string) => void) {
  const wsRef = useRef<WebSocket | null>(null);
  const onMessageRef = useRef<typeof onMessage>(onMessage);
  const reconnectTimeoutRef = useRef<number | null>(null);
  const isUnmountingRef = useRef(false);

  useEffect(() => {
    onMessageRef.current = onMessage;
  }, [onMessage]);

  useEffect(() => {
    const token = localStorage.getItem("jwtToken");
    if (!token) {
      console.error("No JWT found, either relog or you should not be here :)");
      return;
    }

    let reconnectAttempts = 0;

    const connect = () => {
      if (isUnmountingRef.current) {
        return;
      }

      const ws = new WebSocket(`wss://fishtankisu.duckdns.org/api/ws?token=${encodeURIComponent(token)}`);
      wsRef.current = ws;

      ws.onmessage = (event) => {
        onMessageRef.current?.(event.data);
      };

      ws.onopen = () => {
        reconnectAttempts = 0;
        console.log("WebSocket connected");
      };

      ws.onclose = (event) => {
        wsRef.current = null;
        console.log(`WebSocket disconnected (code: ${event.code})`);

        // Avoid reconnects for normal teardown or auth failures.
        if (isUnmountingRef.current || event.code === 1000 || event.code === 1008) {
          return;
        }

        const nextDelayMs = Math.min(1000 * 2 ** reconnectAttempts, 10000);
        reconnectAttempts += 1;
        reconnectTimeoutRef.current = window.setTimeout(connect, nextDelayMs);
      };

      ws.onerror = (err) => {
        console.error("WebSocket error", err);
      };
    };

    isUnmountingRef.current = false;
    connect();

    return () => {
      isUnmountingRef.current = true;

      if (reconnectTimeoutRef.current !== null) {
        window.clearTimeout(reconnectTimeoutRef.current);
        reconnectTimeoutRef.current = null;
      }

      const socket = wsRef.current;
      wsRef.current = null;

      if (socket && (socket.readyState === WebSocket.OPEN || socket.readyState === WebSocket.CONNECTING)) {
        socket.close(1000, "Component unmounted");
      }
    };
  }, []);

  const sendMessage = useCallback((msg: string) => {
    if (!wsRef.current || wsRef.current.readyState !== WebSocket.OPEN) {
      console.warn("WebSocket not connected, message not sent");
      return false;
    }

    wsRef.current.send(msg);
    return true;
  }, []);

  return { sendMessage };
}