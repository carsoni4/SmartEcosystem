'use client';

import { LineChart, Line, ResponsiveContainer, XAxis, YAxis, CartesianGrid, Legend, Tooltip} from 'recharts';
import type { BackendReading } from "../utils/types";
import { getLineChartColors } from '../utils/chartColors';



const getSeries = () => {
    const colors = getLineChartColors();
    return [
        { key: 'ph', dataKey: 'phValue', stroke: colors.ph, name: 'PH' },
        { key: 'water', dataKey: 'turbValue', stroke: colors.water, name: 'Water' },
        { key: 'temp', dataKey: 'tempValue', stroke: colors.temp, name: 'Temperature' },
        { key: 'oxygen', dataKey: 'oxygenValue', stroke: colors.oxygen, name: 'Oxygen' },
    ] as const;
};

// units for each dataKey
const UNITS: { [dataKey: string]: string } = {
    phValue: 'PH',
    turbValue: 'ADC',
    tempValue: '°F',
    oxygenValue: 'mg/L',
};

// keys that can be selected for graph display
type SelectedKey = 'all' | 'ph' | 'water' | 'temp' | 'oxygen';

const LineChartComponent = ({ selected, chartData }: { selected?: SelectedKey; chartData: BackendReading[]}) => {
    const series = getSeries();
    {/* Determine which series to show based on selected prop */}
    const visibleSeries = (!selected || selected === 'all') ? series : series.filter(s => s.key === selected);
    {/* Determine if a single series is selected */}
    const singleSeries = visibleSeries.length === 1 ? visibleSeries[0] : null;
    return (
        <ResponsiveContainer width="100%" height="100%">
                <LineChart data={chartData} margin={{ right: 10, left: 0 }}>
                <CartesianGrid strokeDasharray="5 5" />
                <XAxis
                    dataKey="timestamp"
                    tickMargin={5}
                    tickFormatter={(utcString) => {
                        // Convert UTC timestamp string to local time string
                        const date = new Date(utcString);
                        // Format as HH:MM or whatever you like
                        return date.toLocaleTimeString([], {month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
                    }}
                />
                {/* Conditionally show YAxis only if a single series is selected */}
                {singleSeries ? (<YAxis />) : (<YAxis hide />)}
                <Tooltip content={<CustomTooltip />} />
                <Legend />
                
                {visibleSeries.map(s => (
                    <Line
                        key={s.key}
                        type="monotone"
                        dataKey={s.dataKey}
                        stroke={s.stroke}
                        dot={false}
                        strokeWidth={2}
                    />
                ))}
            </LineChart>
        </ResponsiveContainer>
    );
};

const CustomTooltip = ({ active, payload, label }: { active?: boolean; payload?: any[]; label?: string }) => {
    if (active && payload && payload.length) {
        const localLabel = label ? new Date(label).toLocaleTimeString([], { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' }) : label;
        return (
            <div className="p-4 bg-slate-900 flex flex-col gap-2 rounded-md text-sm">
                <div className="text-lg mb-1">{localLabel}</div>

                {payload.map((p, idx) => {
                    const unit = UNITS[p.dataKey] || ''; // get unit for this dataKey, if none default to empty string
                    return (
                        <div key={idx} className="flex items-center gap-2">
                            <span style={{ width: 10, height: 10, background: p.color || p.stroke, display: 'inline-block', borderRadius: 2 }} />
                            <div className="text-xs text-gray-300">
                                <span className="font-medium">{p.name ?? p.dataKey}:</span>
                                <span className="ml-2">{p.value}{unit ? ` ${unit}` : ''}</span>
                            </div>
                        </div>
                    );
                })}
            </div>
        );
    }
    return null;
};

export default LineChartComponent;