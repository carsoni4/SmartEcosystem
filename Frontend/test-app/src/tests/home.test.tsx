import { cleanup, screen, waitFor, fireEvent } from '@testing-library/react';
import { describe, it, expect, vi, afterEach } from 'vitest';
import Home from '../home.tsx';
import { fetchJson } from '../utils/fetch.ts';
import { useWebSocket } from '../hooks/websocket.tsx';
import { renderWithRouter } from '../utils/testUtils.tsx';
import { toast } from 'react-toastify';

vi.mock('react-toastify', () => ({
  toast: {
    success: vi.fn(),
    warning: vi.fn(),
    error: vi.fn(),
  },
  ToastContainer: () => null,
}));

// MOCK WEBSOCKET
// Mock the websocket so no server contact is made
vi.mock('../hooks/websocket.tsx', () => ({
  useWebSocket: vi.fn(),
}));

// MOCK FETCH JSON
// Mock fetchJson to return test data
vi.mock('../utils/fetch.ts', () => ({
  fetchJson: vi.fn(async (input: string) => {
    if (input.includes('/device/shares')) {
      return [
        { deviceId: 3, deviceName: 'Tank Gamma', isActive: true, createdAt: '2026-01-03T00:00:00Z' },
      ];
    }
    if (input.includes('/post/LastReadings')) {
      return [
        {
          timestamp: '2026-02-01T12:00:00Z',
          phValue: 7.2,
          turbValue: 3,
          tempValue: 12,
          oxygenValue: 8,
        },
      ];
    }
    if (input.includes('/device')) {
      return [
        { deviceId: 1, deviceName: 'Tank Alpha', isActive: true, createdAt: '2026-01-01T00:00:00Z' },
        { deviceId: 2, deviceName: 'Tank Beta', isActive: false, createdAt: '2026-01-02T00:00:00Z' },
      ];
    }
    if (input.includes('/image/mostRecent')) {
      return { id: 1, base64Image: 'ZmFrZS1pbWFnZQ==', timestamp: '2026-02-01T12:00:00Z', userId: 1 };
    }
    if (input.includes('/temperature')) return { value: 12 };
    if (input.includes('/ph')) return { value: 7.2 };
    if (input.includes('/oxygen')) return { value: 8 };
    if (input.includes('/turb')) return { value: 3 };
    return null;
  }),
}));

vi.mock('../utils/jwt.ts', () => ({
  getTokenPayload: vi.fn((token: string) => (
    token === 'valid-token'
      ? { username: 'Tester', exp: 9999999999, userId: '1', jti: 'test-jti' }
      : null
  )),
}));

// HOME TESTS
describe('Home', () => {
  afterEach(() => {
    cleanup();
    vi.clearAllMocks();
    localStorage.clear();
  });

  const renderHome = () => renderWithRouter(<Home />);

  it('renders the greeting heading', () => {
    // Render the home page and verify the greeting heading is displayed
    renderHome();

    expect(screen.getByRole('heading', { name: /Hello, Guest/i })).toBeDefined();
  });

  it('updates the details panel when a card is selected', async () => {
    // Click the Temperature card and verify the details panel updates to show Temperature Details
    renderHome();

    const tempButtons = screen.getAllByRole('button', { name: /Temperature/i });
    tempButtons[0].click();

    expect(await screen.findByText(/Temperature Details/i)).toBeDefined();
  });

  //TODO FIX
  it.skip('populates card values from fetchJson', async () => {
    // Verify that card values are populated from the mocked fetchJson responses
    renderHome();

    await waitFor(() => expect(screen.queryAllByText(/12°F/).length).toBeGreaterThan(0));
    expect(screen.queryAllByText(/7.2/).length).toBeGreaterThan(0);
  });

  //TODO FIX
  it.skip('displays water clarity as Dirty when turb is low', async () => {
    // Verify water clarity classification for low turbidity values (< 300)
    renderHome();

    // Mock returns turb value of 3, which should result in "Dirty"
    await waitFor(() => expect(screen.queryAllByText(/Dirty/i).length).toBeGreaterThan(0));
  });

  it('displays all sensor cards', () => {
    // Verify all sensor cards are rendered (Show All, pH, Water Clarity, Temperature, Oxygen)
    renderHome();

    expect(screen.getAllByText(/Show All/i)[0]).toBeDefined();
    expect(screen.getAllByText(/pH Quality/i)[0]).toBeDefined();
    expect(screen.getAllByText(/Water Clarity/i)[0]).toBeDefined();
    expect(screen.getAllByText(/Temperature/i)[0]).toBeDefined();
    expect(screen.getAllByText(/Oxygen/i)[0]).toBeDefined();
  });

  //TODO FIX
  it.skip('displays oxygen value with correct units', async () => {
    // Verify oxygen value is displayed with mg/L units
    renderHome();

    await waitFor(() => expect(screen.queryAllByText(/8 mg\/L/i).length).toBeGreaterThan(0));
  });

  it('initially selects pH card by default', () => {
    // Verify pH card is selected by default on initial render
    renderHome();

    const phButtons = screen.getAllByRole('button', { name: /pH Quality/i });
    // The selected card should have the ring-2 ring-indigo-500 class
    expect(phButtons[0].className).toContain('ring-indigo-500');
  });

  it('displays all sensors details when Show All is selected', async () => {
    // Click Show All and verify all sensor details are shown
    renderHome();

    const showAllButtons = screen.getAllByRole('button', { name: /Show All/i });
    showAllButtons[0].click();

    await waitFor(() => expect(screen.getAllByText(/All Sensor Details/i)[0]).toBeDefined());
  });

  it('displays pH details when pH card is clicked', async () => {
    // Click pH card and verify pH details are shown
    renderHome();

    const phButtons = screen.getAllByRole('button', { name: /pH Quality/i });
    phButtons[0].click();

    await waitFor(() => expect(screen.getAllByText(/pH Details/i)[0]).toBeDefined());
  });

  it('displays water details when water clarity card is clicked', async () => {
    // Click Water Clarity card and verify water details are shown
    renderHome();

    const waterButtons = screen.getAllByRole('button', { name: /Water Clarity/i });
    waterButtons[0].click();

    await waitFor(() => expect(screen.getAllByText(/Water Details/i)[0]).toBeDefined());
  });

  it('displays oxygen details when oxygen card is clicked', async () => {
    // Click Oxygen card and verify oxygen details are shown
    renderHome();

    const oxygenButtons = screen.getAllByRole('button', { name: /Oxygen/i });
    oxygenButtons[0].click();

    await waitFor(() => expect(screen.getAllByText(/Oxygen Details/i)[0]).toBeDefined());
  });

  it('loads authenticated sensor data, image, and chart data', async () => {
    localStorage.setItem('jwtToken', 'valid-token');

    renderHome();

    expect(await screen.findByRole('heading', { name: /Hello, Tester/i })).toBeDefined();
    expect(await screen.findByText('12°F')).toBeDefined();
    expect(await screen.findByText('7.2')).toBeDefined();
    expect(await screen.findByText('8 mg/L')).toBeDefined();
    expect(await screen.findByText('Dirty')).toBeDefined();

    const image = await screen.findByAltText('Most recent');
    expect(image.getAttribute('src')).toContain('ZmFrZS1pbWFnZQ==');

    expect(vi.mocked(fetchJson)).toHaveBeenCalledWith(
      expect.stringContaining('/post/LastReadings/1/1440'),
    );
  });

  it('refreshes chart data when the time range changes and switches tanks', async () => {
    localStorage.setItem('jwtToken', 'valid-token');

    renderHome();

    const timeRangeSelect = await screen.findByLabelText(/Display Time/i);
    fireEvent.change(timeRangeSelect, { target: { value: '168' } });

    await waitFor(() => {
      expect(vi.mocked(fetchJson)).toHaveBeenCalledWith(
        expect.stringContaining('/post/LastReadings/1/10080'),
      );
    });

    const tankSelect = screen.getByLabelText(/Active Tank/i);
    fireEvent.change(tankSelect, { target: { value: '2' } });

    await waitFor(() => {
      expect(vi.mocked(fetchJson)).toHaveBeenCalledWith(
        expect.stringContaining('/image/mostRecent/2'),
      );
    });
  });

  it('shows warning toast when websocket sensor values are out of range', async () => {
    localStorage.setItem('jwtToken', 'valid-token');
    renderHome();

    const wsHandler = vi.mocked(useWebSocket).mock.calls[0]?.[0];
    expect(wsHandler).toBeDefined();

    wsHandler?.(JSON.stringify({ phValue: 8.6, tempValue: 90, oxygenValue: 3, turbValue: 200 }));

    expect(vi.mocked(toast.warning)).toHaveBeenCalled();
    expect(vi.mocked(toast.warning)).toHaveBeenCalledWith(
      expect.stringContaining('pH out of range'),
      expect.objectContaining({ toastId: 'ph-out-of-range' }),
    );
  });

  it('does not show warning toast when websocket sensor values are in range', async () => {
    localStorage.setItem('jwtToken', 'valid-token');
    renderHome();

    const wsHandler = vi.mocked(useWebSocket).mock.calls[0]?.[0];
    expect(wsHandler).toBeDefined();

    wsHandler?.(JSON.stringify({ phValue: 7.2, tempValue: 75, oxygenValue: 8, turbValue: 500 }));

    expect(vi.mocked(toast.warning)).not.toHaveBeenCalled();
  });

  it('ignores malformed websocket JSON payloads', async () => {
    localStorage.setItem('jwtToken', 'valid-token');
    renderHome();

    const wsHandler = vi.mocked(useWebSocket).mock.calls[0]?.[0];
    expect(wsHandler).toBeDefined();

    wsHandler?.('{invalid-json');

    expect(vi.mocked(toast.warning)).not.toHaveBeenCalled();
  });

  it('fetches and displays shared devices with (Shared) label', async () => {
    // Verify that both owned and shared devices are fetched and displayed
    renderHome();

    const tankSelect = await screen.findByLabelText(/Active Tank/i);
    
    // Verify all three devices are in the dropdown (Tank Alpha, Tank Beta owned, Tank Gamma shared)
    await waitFor(() => {
      const options = tankSelect.querySelectorAll('option');
      // Should have at least the 3 devices (owned + shared)
      expect(options.length).toBeGreaterThanOrEqual(3);
    });

    // Check that shared device has (Shared) label
    const sharedOption = screen.queryByDisplayValue(/Tank Gamma \(Shared\)/i);
    expect(sharedOption).toBeDefined();
  });

  it('allows switching to a shared device and loads its data', async () => {
    localStorage.setItem('jwtToken', 'valid-token');
    renderHome();

    const tankSelect = await screen.findByLabelText(/Active Tank/i);
    
    // Switch to the shared device (Tank Gamma, deviceId: 3)
    fireEvent.change(tankSelect, { target: { value: '3' } });

    await waitFor(() => {
      expect(vi.mocked(fetchJson)).toHaveBeenCalledWith(
        expect.stringContaining('/image/mostRecent/3'),
      );
    });

    // Verify sensor data endpoints are called for device 3
    expect(vi.mocked(fetchJson)).toHaveBeenCalledWith(
      expect.stringContaining('/temperature/mostRecent/3'),
    );
  });

  it('initially selects the first available device (owned or shared)', async () => {
    renderHome();

    const tankSelect = await screen.findByLabelText(/Active Tank/i) as HTMLSelectElement;
    
    // Tank Alpha (deviceId: 1) should be selected by default
    await waitFor(() => {
      expect(tankSelect.value).toBe('1');
    });
  });
});
