import React, { useEffect, useState } from 'react';

const baseIP = import.meta.env.VITE_BASE_API;

interface HistoryImage {
  id: number;
  base64Image: string;
  timestamp: string;
  userId: number;
  deviceId: number;
  detections: number;
}

interface Device {
  deviceId: number;
  name?: string;
  deviceName?: string;
  tankName?: string;
}

const IMAGES_PER_PAGE = 10;

const History: React.FC = () => {
  const [images, setImages] = useState<HistoryImage[]>([]);
  const [devices, setDevices] = useState<Device[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState<number | null>(null);

  const [loading, setLoading] = useState(false);
  const [loadingDevices, setLoadingDevices] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [currentPage, setCurrentPage] = useState(1);
  const [hasNextPage, setHasNextPage] = useState(false);

  const fetchDevices = async () => {
    const token = localStorage.getItem('jwtToken');

    if (!token) {
      setMessage('You must be logged in to view image history.');
      setDevices([]);
      setImages([]);
      return;
    }

    setLoadingDevices(true);
    setMessage(null);

    try {
      const response = await fetch(`${baseIP}/device`, {
        method: 'GET',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const errorText = await response.text();
        setMessage(errorText || 'Failed to load devices.');
        setDevices([]);
        return;
      }

      const data = (await response.json()) as Device[];
      const deviceList = Array.isArray(data) ? data : [];

      setDevices(deviceList);

      if (deviceList.length > 0) {
        setSelectedDeviceId(deviceList[0].deviceId);
        void fetchImagesByPage(deviceList[0].deviceId, 1);
      } else {
        setSelectedDeviceId(null);
        setImages([]);
        setMessage('No devices found.');
      }
    } catch (err) {
      console.error('Error loading devices', err);
      setDevices([]);
      setImages([]);
      setMessage('Error loading devices.');
    } finally {
      setLoadingDevices(false);
    }
  };

  const fetchImagesByPage = async (deviceId: number, page: number) => {
    const token = localStorage.getItem('jwtToken');

    if (!token) {
      setMessage('You must be logged in to view image history.');
      setImages([]);
      return;
    }

    setLoading(true);
    setMessage(null);

    try {
      const response = await fetch(`${baseIP}/image/ByPage/${deviceId}/${page}`, {
        method: 'GET',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        setImages([]);

        if (response.status === 404) {
          setMessage(page === 1 ? 'No images found for this device.' : 'No more images found.');
          setHasNextPage(false);
          return;
        }

        const errorText = await response.text();
        setMessage(errorText || 'Failed to load image history.');
        setHasNextPage(false);
        return;
      }

      const data = (await response.json()) as HistoryImage[];
      const pageImages = Array.isArray(data) ? data : [];

      setImages(pageImages);
      setCurrentPage(page);
      setHasNextPage(pageImages.length === IMAGES_PER_PAGE);

      if (pageImages.length === 0) {
        setMessage(page === 1 ? 'No images found for this device.' : 'No more images found.');
      }
    } catch (err) {
      console.error('Error loading image history', err);
      setImages([]);
      setMessage('Error loading image history.');
      setHasNextPage(false);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void fetchDevices();
  }, []);

  const handleDeviceChange = (event: React.ChangeEvent<HTMLSelectElement>) => {
    const deviceId = Number(event.target.value);

    if (Number.isNaN(deviceId)) {
      setSelectedDeviceId(null);
      setImages([]);
      setMessage('Invalid device selected.');
      return;
    }

    setSelectedDeviceId(deviceId);
    setCurrentPage(1);
    setHasNextPage(false);
    void fetchImagesByPage(deviceId, 1);
  };

  const goToPreviousPage = () => {
    if (selectedDeviceId === null) return;

    const previousPage = Math.max(1, currentPage - 1);
    void fetchImagesByPage(selectedDeviceId, previousPage);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  };

  const goToNextPage = () => {
    if (selectedDeviceId === null) return;

    const nextPage = currentPage + 1;
    void fetchImagesByPage(selectedDeviceId, nextPage);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  };

  const refreshHistory = () => {
    if (selectedDeviceId === null) {
      setMessage('Please select a device first.');
      return;
    }

    void fetchImagesByPage(selectedDeviceId, currentPage);
  };

  const getDeviceLabel = (device: Device) => {
    return (
      device.name ||
      device.deviceName ||
      device.tankName ||
      `Device ${device.deviceId}`
    );
  };

  const formatDate = (timestamp: string) => {
    const date = new Date(timestamp);

    if (Number.isNaN(date.getTime())) {
      return timestamp;
    }

    return date.toLocaleString();
  };

  return (
    <div className="history-page">
      <div className="device-list-card">
        <div className="device-list-main">
          <h2 className="history-title">Image History</h2>
          <p className="settings-subtitle">
            Select a device and view captured tank images, 10 at a time.
          </p>
        </div>

        <div className="settings-field">
          <label className="settings-label" htmlFor="device-select">
            Device
          </label>

          <select
            id="device-select"
            className="settings-input"
            value={selectedDeviceId ?? ''}
            onChange={handleDeviceChange}
            disabled={loadingDevices || loading || devices.length === 0}
          >
            {devices.length === 0 ? (
              <option value="">No devices found</option>
            ) : (
              devices.map((device) => (
                <option key={device.deviceId} value={device.deviceId}>
                  {getDeviceLabel(device)}
                </option>
              ))
            )}
          </select>
        </div>

        <button
          type="button"
          className="settings-button"
          onClick={refreshHistory}
          disabled={loading || loadingDevices || selectedDeviceId === null}
        >
          {loading ? 'Loading...' : 'Refresh History'}
        </button>

        {message && <div className="settings-expiry">{message}</div>}

        {(loadingDevices || loading) && images.length === 0 ? (
          <div className="settings-expiry">Loading image history...</div>
        ) : images.length === 0 ? (
          <div className="settings-expiry">No images found.</div>
        ) : (
          <>
            <div className="settings-expiry">
              Showing page {currentPage} — {images.length} images loaded
            </div>

            <div className="history-image-grid">
              {images.map((image) => (
                <div key={image.id} className="history-image-card">
                  <img
                    src={`data:image/jpeg;base64,${image.base64Image}`}
                    alt={`Tank capture ${image.id}`}
                    className="history-image"
                  />

                  <div className="history-image-info">
                    <div>
                      <strong>Image ID:</strong> {image.id}
                    </div>
                    <div>
                      <strong>Device ID:</strong> {image.deviceId}
                    </div>
                    <div>
                      <strong>Timestamp:</strong> {formatDate(image.timestamp)}
                    </div>
                    <div>
                      <strong>Detections:</strong>{' '}
                      {image.detections === -1 ? 'Not processed yet' : image.detections}
                    </div>
                  </div>
                </div>
              ))}
            </div>

            <div className="device-list-actions">
              <button
                type="button"
                className="device-action-button device-action-button-secondary"
                onClick={goToPreviousPage}
                disabled={loading || currentPage === 1}
              >
                Previous 10
              </button>

              <button
                type="button"
                className="device-action-button"
                onClick={goToNextPage}
                disabled={loading || !hasNextPage}
              >
                Next 10
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  );
};

export default History;