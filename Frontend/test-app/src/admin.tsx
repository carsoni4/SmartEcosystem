import React, { useEffect, useState } from 'react';
import './App.css';
import { fetchJson } from './utils/fetch';
import { ToastContainer, toast } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';

const Admin: React.FC = () => {
  const baseIP = import.meta.env.VITE_BASE_API;
  const [temperature, setTemperature] = useState<number | null>(null);
  const [pH, setPH] = useState<number | null>(null);
  const [oxygen, setOxygen] = useState<number | null>(null);
  const [turb, setTurb] = useState<number | null>(null);
  const [loadingPost, setLoadingPost] = useState(false);
  const [refreshing, setRefreshing] = useState(false);

  const [pHInput, setPHInput] = useState<string>('7.7');
  const [temperatureInput, setTemperatureInput] = useState<string>('70');
  const [oxygenInput, setOxygenInput] = useState<string>('30');
  const [turbInput, setTurbInput] = useState<string>('25');

  const fetchValues = async () => {
    setRefreshing(true);
    try {
      const [t, p, o, tb] = await Promise.all([
        fetchJson<{ value: number }>(`${baseIP}/temperature/getMostRecent`),
        fetchJson<{ value: number }>(`${baseIP}/ph/getMostRecent`),
        fetchJson<{ value: number }>(`${baseIP}/oxygen/getMostRecent`),
        fetchJson<{ value: number }>(`${baseIP}/turb/getMostRecent`),
      ]);

      setTemperature(t?.value ?? null);
      setPH(p?.value ?? null);
      setOxygen(o?.value ?? null);
      setTurb(tb?.value ?? null);
    } catch (err) {
      console.error('Error refreshing values', err);
    } finally {
      setRefreshing(false);
    }
  };

  useEffect(() => {
    fetchValues();
  }, []);

  const handlePost = async (dest: string | undefined, val: number | undefined) => {
    if (!dest) return;

    if (val === undefined || Number.isNaN(val)) {
      toast.error('Please provide a valid numeric value before posting.');
      return;
    }

    setLoadingPost(true);
    try {
      const response = await fetch(`${baseIP}/${dest}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(val),
      });

      if (!response.ok) {
        throw new Error(`HTTP error! Status: ${response.status}`);
      }

      const data = await response.text();
      toast.success(`POST request successful: ${data}`);
    } catch (error) {
      toast.error('POST request failed!');
    } finally {
      setLoadingPost(false);
      fetchValues();
    }
  };

  return (
    <div className="admin-page">
      <div className="admin-panel">
        <h2 className="admin-title">Admin Panel</h2>
        <p className="admin-subtitle">Admin functionalities will be here</p>

        <div className="admin-sections">
          <div className="admin-card">
            <h3 className="admin-card-title">Current Sensor Values</h3>
            <ul className="admin-sensor-list">
              <li className="admin-sensor-item">
                Temperature: {temperature !== null ? `${temperature} °F` : 'Loading...'}
              </li>
              <li className="admin-sensor-item">
                pH: {pH !== null ? pH : 'Loading...'}
              </li>
              <li className="admin-sensor-item">
                Oxygen: {oxygen !== null ? `${oxygen} mg/L` : 'Loading...'}
              </li>
              <li className="admin-sensor-item">
                Turbidity: {turb !== null ? `${turb} ADC` : 'Loading...'}
              </li>
            </ul>
          </div>

          <div className="admin-card">
            <h3 className="admin-card-title">TEST POST</h3>

            <div className="admin-post-grid">
              <div className="admin-input-row">
                <input
                  type="number"
                  step="any"
                  value={pHInput}
                  onChange={(e) => setPHInput(e.target.value)}
                  className="admin-input"
                />
                <button
                  onClick={() => handlePost('ph', pHInput === '' ? undefined : parseFloat(pHInput))}
                  disabled={loadingPost}
                  className="admin-button"
                >
                  {loadingPost ? 'Posting...' : 'Submit pH'}
                </button>
              </div>

              <div className="admin-input-row">
                <input
                  type="number"
                  step="any"
                  value={temperatureInput}
                  onChange={(e) => setTemperatureInput(e.target.value)}
                  className="admin-input"
                />
                <button
                  onClick={() =>
                    handlePost(
                      'temperature',
                      temperatureInput === '' ? undefined : parseFloat(temperatureInput)
                    )
                  }
                  disabled={loadingPost}
                  className="admin-button"
                >
                  {loadingPost ? 'Posting...' : 'Submit Temp'}
                </button>
              </div>

              <div className="admin-input-row">
                <input
                  type="number"
                  step="any"
                  value={oxygenInput}
                  onChange={(e) => setOxygenInput(e.target.value)}
                  className="admin-input"
                />
                <button
                  onClick={() =>
                    handlePost('oxygen', oxygenInput === '' ? undefined : parseFloat(oxygenInput))
                  }
                  disabled={loadingPost}
                  className="admin-button"
                >
                  {loadingPost ? 'Posting...' : 'Submit Oxygen'}
                </button>
              </div>

              <div className="admin-input-row">
                <input
                  type="number"
                  step="any"
                  value={turbInput}
                  onChange={(e) => setTurbInput(e.target.value)}
                  className="admin-input"
                />
                <button
                  onClick={() => handlePost('turb', turbInput === '' ? undefined : parseFloat(turbInput))}
                  disabled={loadingPost}
                  className="admin-button"
                >
                  {loadingPost ? 'Posting...' : 'Submit Turb'}
                </button>
              </div>

              <button
                onClick={fetchValues}
                disabled={refreshing}
                className="admin-button admin-button-secondary"
              >
                {refreshing ? 'Working...' : 'Refresh'}
              </button>
            </div>
          </div>

          <div className="admin-card">
            <h3 className="admin-card-title">TEST WEBSOCKET</h3>
            <button
              onClick={() => handlePost('notification/test', 0)}
              disabled={loadingPost}
              className="admin-button"
            >
              {loadingPost ? 'Posting...' : 'Send WS Test'}
            </button>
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
        />
      </div>
    </div>
  );
};

export default Admin;