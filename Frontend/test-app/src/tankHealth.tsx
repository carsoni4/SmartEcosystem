import React, { useEffect, useState } from 'react';

const TankHealth: React.FC = () => {
  const [temperature, setTemperature] = useState<number | null>(null);
  const [ph, setPH] = useState<number | null>(null);
  const [oxygen, setOxygen] = useState<number | null>(null);
  const [turb, setTurb] = useState<number | null>(null);

  useEffect(() => {
    const fetchTemperature = async () => {
      try {
        const response = await fetch('http://163.192.223.121:5000/temperature/getMostRecent');
        if (!response.ok) throw new Error(`HTTP error! Status: ${response.status}`);
        const data = await response.json();
        setTemperature(data.value);
      } catch (error) {
        console.error('Failed to fetch temperature:', error);
      }
    };

    fetchTemperature();
  }, []);

  useEffect(() => {
    const fetchPH = async () => {
      try {
        const response = await fetch('http://172.172.182.136:5000/ph/getMostRecent');
        if (!response.ok) throw new Error(`HTTP error! Status: ${response.status}`);
        const data = await response.json();
        setPH(data.value);
      } catch (error) {
        console.error('Failed to fetch pH:', error);
      }
    };

    fetchPH();
  }, []);

  useEffect(() => {
    const fetchOxygen = async () => {
      try {
        const response = await fetch('http://172.172.182.136:5000/oxygen/getMostRecent');
        if (!response.ok) throw new Error(`HTTP error! Status: ${response.status}`);
        const data = await response.json();
        setOxygen(data.value);
      } catch (error) {
        console.error('Failed to fetch oxygen:', error);
      }
    };

    fetchOxygen();
  }, []);

  useEffect(() => {
    const fetchTurb = async () => {
      try {
        const response = await fetch('http://172.172.182.136:5000/turb/getMostRecent');
        if (!response.ok) throw new Error(`HTTP error! Status: ${response.status}`);
        const data = await response.json();
        setTurb(data.value);
      } catch (error) {
        console.error('Failed to fetch turbidity:', error);
      }
    };

    fetchTurb();
  }, []);

  return (
    <div className="tank-health-page">
      <div className="tank-health-card">
        <h2 className="tank-health-title">Tank Information</h2>

        <ul className="tank-health-stats">
          <li className="tank-health-stat-item">
            <span className="tank-health-stat-label">Temperature:</span>
            <span className="tank-health-stat-value">
              {temperature !== null ? `${temperature.toFixed(1)}°C` : 'Loading...'}
            </span>
          </li>

          <li className="tank-health-stat-item">
            <span className="tank-health-stat-label">Oxygen Level:</span>
            <span className="tank-health-stat-value">
              {oxygen !== null ? `${oxygen.toFixed(1)}` : 'Loading...'}
            </span>
          </li>

          <li className="tank-health-stat-item">
            <span className="tank-health-stat-label">pH Level:</span>
            <span className="tank-health-stat-value">
              {ph !== null ? `${ph.toFixed(1)}` : 'Loading...'}
            </span>
          </li>

          <li className="tank-health-stat-item">
            <span className="tank-health-stat-label">Turbidity Level:</span>
            <span className="tank-health-stat-value">
              {turb !== null ? `${turb.toFixed(1)}` : 'Loading...'}
            </span>
          </li>
        </ul>
      </div>
    </div>
  );
};

export default TankHealth;