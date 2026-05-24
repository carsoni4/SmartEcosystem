import React, { useCallback, useEffect, useState } from 'react';
import './App.css';
import { fetchJson } from './utils/fetch';
import { ToastContainer, toast } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';
import LineChart from './components/LineChart';
import type { BackendReading, Device, Image } from "./utils/types";
import { getTokenPayload } from './utils/jwt';
import { useWebSocket } from './hooks/websocket';
import { useNavigate } from 'react-router-dom';
import { normalizeDevices } from './utils/deviceResponse';

type CardKey = 'all' | 'ph' | 'water' | 'temp' | 'oxygen';

type SensorKey = 'ph' | 'temp' | 'oxygen' | 'turb';
type ParsedSensorValues = Partial<Record<SensorKey, number>>;
type NullableParsedSensorValues = Partial<Record<SensorKey, number | null>>;

const SENSOR_LIMITS: Record<SensorKey, { min: number; max: number; label: string; unit: string }> = {
    ph: { min: 6.8, max: 7.8, label: 'pH', unit: '' },
    temp: { min: 72, max: 82, label: 'Temperature', unit: '°F' },
    oxygen: { min: 5, max: 14, label: 'Oxygen', unit: 'mg/L' },
    turb: { min: 300, max: 1000, label: 'Turbidity', unit: 'ADC' },
};

const TIME_RANGE_OPTIONS = [
    { label: '3 Hours', hours: 3 },
    { label: '12 Hours', hours: 12 },
    { label: '24 Hours', hours: 24 },
    { label: '7 Days', hours: 168 },
];

const Home: React.FC = () => {

    const alertCooldownRef = React.useRef<Record<SensorKey, number>>({
        ph: 0,
        temp: 0,
        oxygen: 0,
        turb: 0,
    });

    const parseNumericField = (input: unknown): number | null => {
        if (typeof input === 'number' && Number.isFinite(input)) {
            return input;
        }

        if (typeof input === 'string') {
            const parsed = Number(input);
            return Number.isFinite(parsed) ? parsed : null;
        }

        return null;
    };

    const evaluateRangeAlerts = useCallback((values: Partial<Record<SensorKey, number>>) => {
        const now = Date.now();
        const cooldownMs = 60_000;

        (Object.keys(values) as SensorKey[]).forEach((key) => {
            const value = values[key];
            if (value === undefined) {
                return;
            }

            const limits = SENSOR_LIMITS[key];
            if (value >= limits.min && value <= limits.max) {
                return;
            }

            if (now - alertCooldownRef.current[key] < cooldownMs) {
                return;
            }

            const unitSuffix = limits.unit ? ` ${limits.unit}` : '';
            toast.warning(
                `${limits.label} out of range: ${value}${unitSuffix} (expected ${limits.min}-${limits.max}${unitSuffix})`,
                { toastId: `${key}-out-of-range` },
            );
            alertCooldownRef.current[key] = now;
        });
    }, []);

    const parseSensorMessage = useCallback((rawMessage: string): ParsedSensorValues | null => {
        try {
            const parsed = JSON.parse(rawMessage) as Record<string, unknown>;
            const payload = (typeof parsed.payload === 'object' && parsed.payload !== null
                ? parsed.payload
                : parsed) as Record<string, unknown>;

            const extracted: NullableParsedSensorValues = {
                ph: parseNumericField(payload.phValue ?? payload.ph),
                temp: parseNumericField(payload.tempValue ?? payload.temperature ?? payload.temp),
                oxygen: parseNumericField(payload.oxygenValue ?? payload.oxygen),
                turb: parseNumericField(payload.turbValue ?? payload.turbidity ?? payload.turb),
            };

            const hasAnyValue = Object.values(extracted).some((value) => value !== null && value !== undefined);
            if (!hasAnyValue) {
                return null;
            }

            return {
                ph: extracted.ph ?? undefined,
                temp: extracted.temp ?? undefined,
                oxygen: extracted.oxygen ?? undefined,
                turb: extracted.turb ?? undefined,
            };
        } catch {
            return null;
        }
    }, []);

    const handleWebSocketMessage = useCallback((msg: string) => {
        if(msg == "hello") {
            toast.success("Working");
            return;
        }

        const liveValues = parseSensorMessage(msg);
        if (liveValues) {
            evaluateRangeAlerts(liveValues);
        }
    }, [evaluateRangeAlerts, parseSensorMessage]);

    useWebSocket(handleWebSocketMessage);
    const baseIP = import.meta.env.VITE_BASE_API;
    const [selected, setSelected] = useState<CardKey | null>('ph');
    const [temperature, setTemperature] = useState<number | null>(null);
    const [ph, setPH] = useState<number | null>(null);
    const [oxygen, setOxygen] = useState<number | null>(null);
    const [turb, setTurb] = useState<number | null>(null);
    const [refreshing, setRefreshing] = useState(false);
    const [chartData, setChartData] = useState<BackendReading[]>([]);
    const [imageData, setImageData] = useState<Image | null>(null);    const [userSignName, setUserSignName] = useState<string | null>(null);
    const [devices, setDevices] = useState<Device[]>([]);
    const [selectedDevice, setSelectedDevice] = useState<number | null>(null);
    const [selectedTimeRangeHours, setSelectedTimeRangeHours] = useState<number>(24);
    const navigate = useNavigate();

    const fetchDevices = async () => {
        try{
                const [ownedResult, sharedResult] = await Promise.all([
                    fetchJson<unknown>(`${baseIP}/device`),
                    fetchJson<unknown>(`${baseIP}/device/shares`)
                ]);
                const normalizedOwned = normalizeDevices(ownedResult || []);
                const normalizedShared = normalizeDevices(sharedResult || []);
                
                // Comebine all devices into one list
                const allDevices = [
                    ...normalizedOwned.map(d => ({ ...d, isShared: false })),
                    ...normalizedShared.map(d => ({ ...d, isShared: true }))
                ];
                
                setDevices(allDevices as Device[]);

                if (allDevices.length > 0) {
                    setSelectedDevice(allDevices[0].deviceId);
                } else {
                    setSelectedDevice(null);
                }
            }
            catch (err)
            {
                console.error(err);
                setDevices([]);
                setSelectedDevice(null);
            }
    }

    const fetchChartData = async () => {
        try {
            if (selectedDevice === null) {
                return;
            }

            const token = localStorage.getItem("jwtToken");
            if (!token) {
                console.error("No Token");
                navigate("/login");
                return;
            }

            setUserSignName(getTokenPayload(token)?.username ?? null);

            const readingCount = selectedTimeRangeHours * 60;
            const data = await fetchJson<BackendReading[]>(`${baseIP}/post/LastReadings/${selectedDevice}/${readingCount}`);
            if(data === null)
                return;
            //TODO: Make sure this is correct error handling?

            const formatted = data.map(r => ({
                timestamp: r.timestamp, // X-axis label
                phValue: r.phValue,
                turbValue: r.turbValue,
                tempValue: r.tempValue,
                oxygenValue: r.oxygenValue
            }));

            setChartData(formatted);
        }
        catch (err) {
            console.error("Error fetching chart data:", err);
        }
    };

    const fetchImage = async () => {
        try {
            const token = localStorage.getItem("jwtToken");
            if (!token) {
                console.error("No Token");
                return;
            }

            const result = await fetchJson<Image>(`${baseIP}/image/mostRecent/${selectedDevice as number}`);
            if (result?.base64Image) {
                setImageData(result);
            } else {
                console.error("No image returned.");
            }
        } catch (err) {
            console.error("Error fetching image:", err);
        }
    };

    const waterClarityClass = (q: string | null) => {
        if (q === "Clear") return "text-green-400";
        if (q === "Cloudy") return "text-yellow-400";
        if (q === "Dirty") return "text-red-400";
        return "text-gray-400";
    };

    const [waterClarity, setWaterClarity] = useState<string | null>("");
    const getWaterClarity = (turb: number | null) => {
        if (turb === null) {
            setWaterClarity("Unknown");
            return;
        } else if (turb >= 600) {
            setWaterClarity("Clear");
        } else if (turb >= 300 && turb < 600) {
            setWaterClarity("Cloudy");
        } else {
            setWaterClarity("Dirty");
        }
    };

    const fetchValues = async () => {
        if (refreshing) return; // prevent overlapping refreshes
        setRefreshing(true);
        try {
            const [t, p, o, tb] = await Promise.all([
                fetchJson<{ value: number }>(`${baseIP}/temperature/mostRecent/${selectedDevice}`),
                fetchJson<{ value: number }>(`${baseIP}/ph/mostRecent/${selectedDevice}`),
                fetchJson<{ value: number }>(`${baseIP}/oxygen/mostRecent/${selectedDevice}`),
                fetchJson<{ value: number }>(`${baseIP}/turb/mostRecent/${selectedDevice}`),
            ]);

            setTemperature(t?.value ?? null);
            setPH(p?.value ?? null);
            setOxygen(o?.value ?? null);
            setTurb(tb?.value ?? null);
            getWaterClarity(tb?.value ?? null);
            //Dont really see a need for this. - Carson
            //toast.success('Values refreshed successfully');
        } catch (err) {
            toast.error('Error refreshing values');
            console.error('Error refreshing values', err);
        } finally {
            setRefreshing(false);
        }
    };

    useEffect(() => {
        const LoadData = async () => {
            await fetchDevices();
        };
        LoadData();
    }, []);

    useEffect(() => {
        const LoadData = async () => {
            if (selectedDevice !== null) {
                    await fetchImage();
                    await fetchValues();
            }
        };
            LoadData();
        }, 
    [selectedDevice]);

    useEffect(() => {
        const loadChartData = async () => {
            if (selectedDevice !== null) {
                await fetchChartData();
            }
        };

        loadChartData();
    }, [selectedDevice, selectedTimeRangeHours]);
    

    const cards: { key: CardKey; title: string; value?: React.ReactNode }[] = [
        { key: 'all', title: 'Show All' },
        { key: 'ph', title: 'pH Quality', value: ph !== null ? ph.toString() : 'Loading...' },
        { key: 'water', title: 'Water Clarity', value: <span className={waterClarityClass(waterClarity)}>{waterClarity ?? 'Loading...'}</span> },
        { key: 'temp', title: 'Temperature', value: temperature !== null ? `${temperature}°F` : 'Loading...' },
        { key: 'oxygen', title: 'Oxygen', value: oxygen !== null ? `${oxygen.toString()} mg/L` : 'Loading...' },
    ];

    return (
        <div>
            <div className="home-page-shell flex items-center justify-center">
                <div className="home-dashboard ml-8 mr-8 max-w-7xl mx-auto mt-16">
                    <div className="home-topbar flex items-center justify-between mb-6">
                        <div className="home-greeting-group">
                            <h1 className="home-greeting text-3xl font-semibold">
                                Hello, {userSignName ?? 'Guest'}
                            </h1>
                        </div>

                        <div className="flex flex-col md:flex-row md:items-end gap-3">
                            <div className="home-device-select-wrap">
                                <label htmlFor="homeTankSelect" className="home-device-select-label">
                                    Active Tank
                                </label>
                                <select
                                    id="homeTankSelect"
                                    value={selectedDevice ?? ""}
                                    onChange={(e) => {
                                        const nextValue = e.target.value;
                                        setSelectedDevice(nextValue ? Number(nextValue) : null);
                                    }}
                                    className="home-device-select bg-gray-800 text-gray-100 border border-gray-700 rounded-md p-2 text-sm w-full md:w-auto"
                                >
                                    {devices.length === 0 ? (
                                        <option className="home-device-option" value="" disabled>
                                            No devices available
                                        </option>
                                    ) : (
                                        devices.map((d) => (
                                            <option className="home-device-option" key={d.deviceId} value={d.deviceId}>
                                                {d.deviceName}{(d as any).isShared ? ' (Shared)' : ''}
                                            </option>
                                        ))
                                    )}
                                </select>
                            </div>

                            <div className="home-device-select-wrap">
                                <label htmlFor="homeTimeRangeSelect" className="home-device-select-label">
                                    Display Time
                                </label>
                                <select
                                    id="homeTimeRangeSelect"
                                    value={selectedTimeRangeHours}
                                    onChange={(e) => setSelectedTimeRangeHours(Number(e.target.value))}
                                    className="home-device-select bg-gray-800 text-gray-100 border border-gray-700 rounded-md p-2 text-sm w-full md:w-auto"
                                >
                                    {TIME_RANGE_OPTIONS.map((option) => (
                                        <option key={option.hours} value={option.hours}>
                                            {option.label}
                                        </option>
                                    ))}
                                </select>
                            </div>
                        </div>
                    </div>
                    <div className="home-main-grid grid grid-cols-1 lg:grid-cols-6 gap-6">
                        <div className="home-cards-column lg:col-span-1 space-y-6">
                            {cards.map((c) => (
                                <button
                                    key={c.key}
                                    onClick={() => setSelected(c.key)}
                                    className={`home-sensor-card w-full text-left rounded-lg transition-transform transform-gpu hover:-translate-y-1 hover:scale-[1.01] focus:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 flex justify-between items-center bg-gray-800 text-gray-100 p-4 shadow-sm ${selected === c.key ? 'ring-2 ring-indigo-500' : ''}`}>
                                    <div>
                                        <h3 className="text-m font-medium">{c.title}</h3>
                                        <p className="text-xs text-gray-400">{c.value}</p>
                                    </div>
                                    <div className="text-xs text-gray-400">›</div>
                                </button>
                            ))}
                        </div>

                        <div className="home-content-column lg:col-span-5 space-y-6">
                            <div className="home-graph-card bg-gray-800 text-gray-100 p-6 rounded-lg shadow-sm">
                                <h2 className="text-lg font-semibold mb-2">Graph</h2>
                                <div className="home-graph-canvas h-64 flex items-center justify-center">
                                    <LineChart selected={selected ?? 'all'} chartData={chartData} />
                                </div>
                            </div>

                            <div className="home-detail-grid grid grid-cols-1 lg:grid-cols-2 gap-6">
                                <div className="home-overview-card bg-gray-800 text-gray-100 p-4 rounded-lg shadow-sm">
                                    <h2 className="text-lg font-semibold">Overview</h2>
                                    <p className="text-xs text-gray-400">Overview text here</p>
                                    <div className="mt-3 border-t border-gray-700 pt-3">
                                        {selected === 'ph' && <div>
                                            <h4 className="text-sm font-medium">pH Details</h4>
                                            <p className="text-xs text-gray-400">Last reading: {ph}</p>
                                        </div>}
                                        {selected === 'water' && <div>
                                            <h4 className="text-sm font-medium">Water Details</h4>
                                            <p className="text-xs text-gray-400">Estimated Clarity: <span className={waterClarityClass(waterClarity)}>{waterClarity ?? 'Loading...'}</span></p>
                                            <p className="text-xs text-gray-400">Turbidity: {turb !== null ? `${turb} ADC` : 'Loading...'}</p>
                                        </div>}
                                        {selected === 'temp' && <div>
                                            <h4 className="text-sm font-medium">Temperature Details</h4>
                                            <p className="text-xs text-gray-400">Last reading: {temperature}°F</p>
                                        </div>}
                                        {selected === 'oxygen' && <div>
                                            <h4 className="text-sm font-medium">Oxygen Details</h4>
                                            <p className="text-xs text-gray-400">Last reading: {oxygen} mg/L</p>
                                        </div>}
                                        {selected === 'all' && <div>
                                            <h4 className="text-sm font-medium">All Sensor Details</h4>
                                            <p className="text-xs text-gray-400">pH: {ph}</p>
                                            <p className="text-xs text-gray-400">Water Clarity: <span className={waterClarityClass(waterClarity)}>{waterClarity ?? 'Loading...'}</span></p>
                                            <p className="text-xs text-gray-400">Turbidity: {turb !== null ? `${turb} ADC` : 'Loading...'}</p>
                                            <p className="text-xs text-gray-400">Temperature: {temperature}°F</p>
                                            <p className="text-xs text-gray-400">Oxygen: {oxygen} mg/L</p>
                                        </div>}
                                    </div>
                                </div>

                                <div className="home-image-card bg-gray-800 text-gray-100 p-6 rounded-lg shadow-sm">
                                    <h2 className="text-lg font-semibold mb-2">Most Recent Image</h2>
                                    {imageData ? (
                                        <>
                                            <img
                                                src={`data:image/jpeg;base64,${imageData.base64Image}`}
                                                alt="Most recent"
                                                className="home-recent-image mt-2 rounded-lg max-w-full border border-gray-700"
                                            />

                                            <p className="text-sm text-gray-300 mt-3 mb-2">
                                                Fish Detected: {imageData.detections}
                                            </p>
                                        </>
                                    ) : (
                                        <p className="text-xs text-gray-400">Loading image...</p>
                                    )}
                                </div>
                            </div>
                        </div>
                    </div>
                </div>
            </div>

            <ToastContainer
                position="top-right"
                autoClose={5000}
                hideProgressBar={false}
                newestOnTop={true}
                closeOnClick
                rtl={false}
                pauseOnFocusLoss
                draggable
                pauseOnHover
                theme="dark"
            />
        </div>
    );
};

export default Home;
