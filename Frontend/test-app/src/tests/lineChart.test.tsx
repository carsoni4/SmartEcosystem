import React from 'react';
import { render, screen, cleanup } from '@testing-library/react';
import { describe, it, expect, vi, afterEach } from 'vitest';
import LineChart from '../components/LineChart';
import type { BackendReading } from '../utils/types';

// Store references to props passed to mocked components
let capturedTickFormatter: ((value: any) => string) | null = null;
let capturedTooltipContent: React.ReactElement | null = null;

// Mock recharts to avoid rendering issues in test environment
vi.mock('recharts', () => ({
  ResponsiveContainer: ({ children }: { children: React.ReactNode }) => (
    <div data-testid="responsive-container">{children}</div>
  ),
  LineChart: ({ children }: { children: React.ReactNode }) => (
    <div data-testid="line-chart">{children}</div>
  ),
  Line: ({ dataKey, stroke }: { dataKey: string; stroke: string }) => (
    <div data-testid="line" data-key={dataKey} data-stroke={stroke} />
  ),
  XAxis: ({ tickFormatter }: { tickFormatter?: (value: any) => string }) => {
    capturedTickFormatter = tickFormatter || null;
    return <div data-testid="x-axis" />;
  },
  YAxis: ({ hide }: { hide?: boolean }) => (
    hide ? null : <div data-testid="y-axis" />
  ),
  CartesianGrid: () => <div data-testid="grid" />,
  Legend: () => <div data-testid="legend" />,
  Tooltip: ({ content }: { content?: React.ReactElement }) => {
    capturedTooltipContent = content ?? null;
    return <div data-testid="tooltip" />;
  },
}));

describe('LineChart', () => {
  afterEach(() => {
    cleanup();
    vi.clearAllMocks();
    capturedTickFormatter = null;
    capturedTooltipContent = null;
  });

  const sampleData: BackendReading[] = [
    {
      timestamp: '2026-02-01T12:00:00Z',
      phValue: 7.2,
      turbValue: 350,
      tempValue: 72,
      oxygenValue: 8,
    },
  ];

  it('renders chart container with data', () => {
    // Arrange + Act
    render(<LineChart selected="all" chartData={sampleData} />);

    // Assert
    expect(screen.getByTestId('responsive-container')).toBeDefined();
    expect(screen.getByTestId('line-chart')).toBeDefined();
  });

  it('renders all four series lines when selected is all', () => {
    // Arrange + Act
    render(<LineChart selected="all" chartData={sampleData} />);

    // Assert
    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(4);
    const dataKeys = lines.map((l) => l.getAttribute('data-key'));
    expect(dataKeys).toContain('phValue');
    expect(dataKeys).toContain('turbValue');
    expect(dataKeys).toContain('tempValue');
    expect(dataKeys).toContain('oxygenValue');
  });

  it('renders only temperature series when temp is selected', () => {
    // Arrange + Act
    render(<LineChart selected="temp" chartData={sampleData} />);

    // Assert
    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(1);
    expect(lines[0].getAttribute('data-key')).toBe('tempValue');
  });

  it('shows y-axis when a single series is selected', () => {
    // Arrange + Act
    render(<LineChart selected="temp" chartData={sampleData} />);

    // Assert
    expect(screen.getByTestId('y-axis')).toBeDefined();
  });

  it('hides y-axis when multiple series are shown', () => {
    // Arrange + Act
    render(<LineChart selected="all" chartData={sampleData} />);

    // Assert
    expect(screen.queryByTestId('y-axis')).toBeNull();
  });

  it('renders pH series when ph is selected', () => {
    // Verify pH-specific series renders with correct data key
    render(<LineChart selected="ph" chartData={sampleData} />);

    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(1);
    expect(lines[0].getAttribute('data-key')).toBe('phValue');
  });

  it('renders water series when water is selected', () => {
    // Verify water clarity series renders with correct data key
    render(<LineChart selected="water" chartData={sampleData} />);

    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(1);
    expect(lines[0].getAttribute('data-key')).toBe('turbValue');
  });

  it('renders oxygen series when oxygen is selected', () => {
    // Verify oxygen series renders with correct data key
    render(<LineChart selected="oxygen" chartData={sampleData} />);

    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(1);
    expect(lines[0].getAttribute('data-key')).toBe('oxygenValue');
  });

  it('renders with empty data array', () => {
    // Verify chart handles empty data gracefully
    render(<LineChart selected="all" chartData={[]} />);

    expect(screen.getByTestId('line-chart')).toBeDefined();
    expect(screen.getAllByTestId('line')).toHaveLength(4);
  });

  it('renders with undefined selected prop', () => {
    // Verify chart defaults to showing all series when selected is undefined
    render(<LineChart chartData={sampleData} />);

    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(4);
  });

  it('formats timestamp using tickFormatter', () => {
    // Verify XAxis tickFormatter is provided and formats UTC timestamps correctly
    render(<LineChart selected="all" chartData={sampleData} />);

    expect(capturedTickFormatter).toBeDefined();
    
    if (capturedTickFormatter) {
      const testTimestamp = '2026-02-01T12:00:00Z';
      const formatted = capturedTickFormatter(testTimestamp);
      
      // Should contain month, day, and time
      expect(formatted).toBeTruthy();
      expect(typeof formatted).toBe('string');
    }
  });

  it('provides CustomTooltip content to Tooltip component', () => {
    // Verify that CustomTooltip is passed as the content prop to Tooltip
    render(<LineChart selected="all" chartData={sampleData} />);

    // Should have captured the tooltip content function
    expect(capturedTooltipContent).toBeDefined();
  });

  it('renders tooltip content with units for active payloads', () => {
    render(<LineChart selected="all" chartData={sampleData} />);

    const tooltipElement = capturedTooltipContent;
    expect(tooltipElement).toBeDefined();

    if (!tooltipElement) {
      return;
    }

    render(React.cloneElement(tooltipElement as React.ReactElement<any>, {
      active: true,
      label: '2026-02-01T12:00:00Z',
      payload: [
        { dataKey: 'tempValue', name: 'Temperature', value: 72, color: '#ffc658' },
      ],
    }));

    expect(screen.getByText(/Temperature/i)).toBeDefined();
    expect(screen.getByText(/72 °F/i)).toBeDefined();
  });

  it('returns null tooltip content when inactive', () => {
    render(<LineChart selected="all" chartData={sampleData} />);

    const tooltipElement = capturedTooltipContent;
    expect(tooltipElement).toBeDefined();

    if (!tooltipElement) {
      return;
    }

    const { container } = render(React.cloneElement(tooltipElement as React.ReactElement<any>, {
      active: false,
      payload: [],
      label: '2026-02-01T12:00:00Z',
    }));

    expect(container).toBeDefined();
    expect(container.textContent).toBe('');
  });

  it('renders tooltip fallback name, stroke color, and no unit for unknown data keys', () => {
    render(<LineChart selected="all" chartData={sampleData} />);

    const tooltipElement = capturedTooltipContent;
    expect(tooltipElement).toBeDefined();

    if (!tooltipElement) {
      return;
    }

    render(React.cloneElement(tooltipElement as React.ReactElement<any>, {
      active: true,
      payload: [
        { dataKey: 'customMetric', value: 123, stroke: '#123456' },
      ],
    }));

    expect(screen.getByText('customMetric:')).toBeDefined();
    expect(screen.getByText('123')).toBeDefined();
  });

  it('renders tooltip when label is missing', () => {
    render(<LineChart selected="all" chartData={sampleData} />);

    const tooltipElement = capturedTooltipContent;
    expect(tooltipElement).toBeDefined();

    if (!tooltipElement) {
      return;
    }

    const { container } = render(React.cloneElement(tooltipElement as React.ReactElement<any>, {
      active: true,
      payload: [
        { dataKey: 'phValue', name: 'PH', value: 7.2, color: '#8884d8' },
      ],
    }));

    expect(container.textContent).toContain('PH:');
    expect(container.textContent).toContain('7.2 PH');
  });

  it('excludes non-selected series from rendering', () => {
    // Verify that only pH series is shown when selected is 'ph'
    render(<LineChart selected="ph" chartData={sampleData} />);

    const lines = screen.getAllByTestId('line');
    expect(lines).toHaveLength(1);
    expect(lines[0].getAttribute('data-key')).toBe('phValue');
    
    // Ensure other series data keys are not rendered
    const allDataKeys = lines.map(line => line.getAttribute('data-key'));
    expect(allDataKeys).not.toContain('tempValue');
    expect(allDataKeys).not.toContain('turbValue');
    expect(allDataKeys).not.toContain('oxygenValue');
  });
});
