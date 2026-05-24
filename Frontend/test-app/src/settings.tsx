import React, { useState, useEffect, useRef } from 'react';
import type { Device } from './utils/types';
import { fetchJson } from './utils/fetch';
import { normalizeDevices } from './utils/deviceResponse';
import {
  DEFAULT_LINE_COLORS,
  type ChartLineColorKey,
  type ChartLineColors,
  getLineChartColors,
  resetLineChartColors,
  saveLineChartColors,
} from './utils/chartColors';
//import { getTokenPayload } from './utils/jwt';

type ShareView = 'send' | 'pending' | 'manage';

interface PendingInvite {
  deviceId: number;
  deviceName: string;
  ownerName: string;
  ownerEmail: string;
  createdAt: string;
}

interface SharedUser {
  userId: number;
  username: string;
  email: string;
  type: string;
}

interface FeedConfig {
  id: number;
  deviceId: number;
  interval: number;
  rotations: number;
}

const baseIP = import.meta.env.VITE_BASE_API;

const Settings: React.FC = () => {
  const [deviceName, setDeviceName] = useState('');
  const [pairCode, setPairCode] = useState<string | null>(null);
  const [expiresIn, setExpiresIn] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [devices, setDevices] = useState<Device[]>([]);
  const [editingDeviceId, setEditingDeviceId] = useState<number | null>(null);
  const [editDeviceName, setEditDeviceName] = useState('');
  const [actionLoadingDeviceId, setActionLoadingDeviceId] = useState<number | null>(null);
  const [pendingRemoveDeviceId, setPendingRemoveDeviceId] = useState<number | null>(null);

  const [pelletCount, setPelletCount] = useState('');
  const [feedFrequencyMinutes, setFeedFrequencyMinutes] = useState('');
  const [selectedFeedDeviceId, setSelectedFeedDeviceId] = useState<number | null>(null);
  const [currentFeedConfig, setCurrentFeedConfig] = useState<FeedConfig | null>(null);
  const [feedConfigSaving, setFeedConfigSaving] = useState(false);
  const [feedConfigLoading, setFeedConfigLoading] = useState(false);
  const [feedConfigMessage, setFeedConfigMessage] = useState<string | null>(null);

  const [lineColors, setLineColors] = useState<ChartLineColors>(() => getLineChartColors());
  const [lineColorMessage, setLineColorMessage] = useState<string | null>(null);
  const [shareDeviceId, setShareDeviceId] = useState<number | null>(null);
  const [shareEmail, setShareEmail] = useState('');
  const [shareLoading, setShareLoading] = useState(false);
  const [shareMessage, setShareMessage] = useState<string | null>(null);
  const [shareMessageIsError, setShareMessageIsError] = useState(false);
  const [shareView, setShareView] = useState<ShareView>('send');
  const [pendingInvites, setPendingInvites] = useState<PendingInvite[]>([]);
  const [pendingInvitesLoading, setPendingInvitesLoading] = useState(false);
  const [pendingInvitesMessage, setPendingInvitesMessage] = useState<string | null>(null);
  const [pendingInvitesError, setPendingInvitesError] = useState(false);
  const [manageDeviceId, setManageDeviceId] = useState<number | null>(null);
  const [sharedUsers, setSharedUsers] = useState<SharedUser[]>([]);
  const [sharedUsersLoading, setSharedUsersLoading] = useState(false);
  const [sharedUsersMessage, setSharedUsersMessage] = useState<string | null>(null);
  const [sharedUsersError, setSharedUsersError] = useState(false);
  const [revokingUserId, setRevokingUserId] = useState<number | null>(null);

  const timerRef = useRef<number | null>(null);
  const previousDevicesRef = useRef<Device[]>([]);
  const latestFeedRequestRef = useRef<number | null>(null);

  const activeDevices = devices.filter((device) => device.isActive);

  const fetchFeedConfig = async (deviceId: number) => {
    const token = localStorage.getItem('jwtToken');

    latestFeedRequestRef.current = deviceId;

    if (!token) {
      setFeedConfigMessage('You must be logged in to load feeding settings.');
      setCurrentFeedConfig(null);
      setPelletCount('');
      setFeedFrequencyMinutes('');
      return;
    }

    setFeedConfigLoading(true);
    setFeedConfigMessage(null);

    try {
      const response = await fetch(`${baseIP}/feed/user/${deviceId}`, {
        method: 'GET',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (latestFeedRequestRef.current !== deviceId) {
        return;
      }

      if (!response.ok) {
        setCurrentFeedConfig(null);
        setPelletCount('');
        setFeedFrequencyMinutes('');

        const errorText = await response.text();
        setFeedConfigMessage(errorText || 'Error loading feeding schedule.');
        return;
      }

      const data = (await response.json()) as FeedConfig;

      if (latestFeedRequestRef.current !== deviceId) {
        return;
      }

      setCurrentFeedConfig(data);
      setPelletCount(data.rotations?.toString() ?? '0');
      setFeedFrequencyMinutes(data.interval?.toString() ?? '0');
    } catch (err) {
      console.error('Error loading feeding schedule', err);

      if (latestFeedRequestRef.current === deviceId) {
        setCurrentFeedConfig(null);
        setPelletCount('');
        setFeedFrequencyMinutes('');
        setFeedConfigMessage('Error loading feeding schedule.');
      }
    } finally {
      if (latestFeedRequestRef.current === deviceId) {
        setFeedConfigLoading(false);
      }
    }
  };

  const handleFeedDeviceChange = (deviceId: number | null) => {
    setSelectedFeedDeviceId(deviceId);
    setCurrentFeedConfig(null);
    setFeedConfigMessage(null);
    setPelletCount('');
    setFeedFrequencyMinutes('');

    if (deviceId === null) {
      latestFeedRequestRef.current = null;
      return;
    }

    void fetchFeedConfig(deviceId);
  };

  const fetchDevices = async (options?: { reloadOnConnect?: boolean }) => {
    try {
      const data = await fetchJson<unknown>(`${baseIP}/device`);
      const normalizedDevices = normalizeDevices(data);

      if (options?.reloadOnConnect) {
        const previousById = new Map(previousDevicesRef.current.map((device) => [device.deviceId, device]));
        const justConnected = normalizedDevices.some((device) => {
          const previous = previousById.get(device.deviceId);
          return device.isActive && previous && !previous.isActive;
        });

        if (justConnected) {
          window.location.reload();
          return;
        }
      }

      previousDevicesRef.current = normalizedDevices;
      setDevices(normalizedDevices);

      setSelectedFeedDeviceId((previousSelectedId) => {
        const stillActive =
          previousSelectedId !== null &&
          normalizedDevices.some((device) => device.deviceId === previousSelectedId && device.isActive);

        if (stillActive) {
          return previousSelectedId;
        }

        const firstActive = normalizedDevices.find((device) => device.isActive) ?? null;
        return firstActive ? firstActive.deviceId : null;
      });
    } catch (err) {
      console.error('Error fetching devices', err);
      previousDevicesRef.current = [];
      setDevices([]);
      setSelectedFeedDeviceId(null);
    }
  };

  useEffect(() => {
    void fetchDevices();
  }, []);

  useEffect(() => {
    if (shareView === 'pending') {
      void fetchPendingInvites();
    }
  }, [shareView]);

  useEffect(() => {
    if (shareView === 'manage' && manageDeviceId !== null) {
      void fetchSharedUsers(manageDeviceId);
    }
  }, [shareView, manageDeviceId]);

  useEffect(() => {
    if (!pairCode || expiresIn === null || expiresIn <= 0) {
      return;
    }

    const intervalId = window.setInterval(() => {
      void fetchDevices({ reloadOnConnect: true });
    }, 2000);

    return () => {
      clearInterval(intervalId);
    };
  }, [pairCode, expiresIn]);

  useEffect(() => {
    if (expiresIn === null || expiresIn <= 0) {
      if (timerRef.current !== null) {
        clearInterval(timerRef.current);
        timerRef.current = null;
      }
      return;
    }

    timerRef.current = window.setInterval(() => {
      setExpiresIn((prev) => {
        if (prev === null || prev <= 1) {
          if (timerRef.current !== null) {
            clearInterval(timerRef.current);
            timerRef.current = null;
          }
          return 0;
        }
        return prev - 1;
      });
    }, 1000);

    return () => {
      if (timerRef.current !== null) {
        clearInterval(timerRef.current);
        timerRef.current = null;
      }
    };
  }, [expiresIn]);

  useEffect(() => {
    if (selectedFeedDeviceId === null) {
      latestFeedRequestRef.current = null;
      setCurrentFeedConfig(null);
      setPelletCount('');
      setFeedFrequencyMinutes('');
      setFeedConfigMessage(null);
      return;
    }

    void fetchFeedConfig(selectedFeedDeviceId);
  }, [selectedFeedDeviceId]);

  const formatTime = (seconds: number) => {
    const minutes = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${minutes}:${secs.toString().padStart(2, '0')}`;
  };

  const handleGenerateCode = async () => {
    if (!deviceName.trim()) {
      setError('Please enter a device name.');
      return;
    }

    setError(null);
    setLoading(true);
    setPairCode(null);
    setExpiresIn(null);

    try {
      const token = localStorage.getItem('jwtToken');

      if (!token) {
        console.error('No Token');
        setError('You must be logged in to pair a device.');
        return;
      }

      const response = await fetch(`${baseIP}/device/pair`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`,
        },
        body: JSON.stringify(deviceName.trim()),
      });

      if (!response.ok) {
        const msg = await response.text();
        setError(msg || 'Failed to generate pairing code.');
        return;
      }

      const data = await response.json();
      setPairCode(data.code);
      setExpiresIn(data.expiresInMinutes * 60);
      await fetchDevices();
    } catch (err) {
      console.error(err);
      setError('An error occurred. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  const handleRemoveDevice = async (deviceId: number) => {
    setError(null);
    setActionLoadingDeviceId(deviceId);

    try {
      const token = localStorage.getItem('jwtToken');
      if (!token) {
        setError('You must be logged in to modify devices.');
        return;
      }

      const response = await fetch(`${baseIP}/device/${deviceId}`, {
        method: 'DELETE',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const msg = await response.text();
        setError(msg || 'Failed to remove device.');
        return;
      }

      setDevices((prev) =>
        prev.map((device) =>
          device.deviceId === deviceId ? { ...device, isActive: false } : device,
        ),
      );

      if (selectedFeedDeviceId === deviceId) {
        handleFeedDeviceChange(null);
      }

      setPendingRemoveDeviceId(null);
    } catch (err) {
      console.error(err);
      setError('An error occurred while removing the device.');
    } finally {
      setActionLoadingDeviceId(null);
    }
  };

  const handleStartEditName = (device: Device) => {
    setError(null);
    setPendingRemoveDeviceId(null);
    setEditingDeviceId(device.deviceId);
    setEditDeviceName(device.deviceName);
  };

  const handleCancelEditName = () => {
    setEditingDeviceId(null);
    setEditDeviceName('');
  };

  const handleSaveEditName = async (deviceId: number) => {
    const trimmedName = editDeviceName.trim();
    if (!trimmedName) {
      setError('Device name cannot be empty.');
      return;
    }

    setError(null);
    setActionLoadingDeviceId(deviceId);

    try {
      const token = localStorage.getItem('jwtToken');
      if (!token) {
        setError('You must be logged in to modify devices.');
        return;
      }

      const response = await fetch(`${baseIP}/device/${deviceId}/name`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`,
        },
        body: JSON.stringify(trimmedName),
      });

      if (!response.ok) {
        const msg = await response.text();
        setError(msg || 'Failed to update device name.');
        return;
      }

      setDevices((prev) =>
        prev.map((device) =>
          device.deviceId === deviceId ? { ...device, deviceName: trimmedName } : device,
        ),
      );
      setEditingDeviceId(null);
      setEditDeviceName('');
    } catch (err) {
      console.error(err);
      setError('An error occurred while updating the device name.');
    } finally {
      setActionLoadingDeviceId(null);
    }
  };

  const handleConfirmFeedingSchedule = async () => {
    setFeedConfigMessage(null);

    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setFeedConfigMessage('You must be logged in to save feeding settings.');
      return;
    }

    const rotationValue = Number(pelletCount);
    const frequencyValue = Number(feedFrequencyMinutes);

    if (!Number.isInteger(rotationValue) || rotationValue < 0) {
      setFeedConfigMessage('Rotations must be a whole number.');
      return;
    }

    if (!Number.isInteger(frequencyValue) || frequencyValue < 0) {
      setFeedConfigMessage('Frequency must be a whole number in minutes.');
      return;
    }

    if (selectedFeedDeviceId === null) {
      setFeedConfigMessage('Select a tank to save feeding settings.');
      return;
    }

    setFeedConfigSaving(true);

    try {
      const payload = {
        id: currentFeedConfig?.id ?? 0,
        interval: frequencyValue,
        rotations: rotationValue,
        deviceId: selectedFeedDeviceId,
      };

      const response = await fetch(`${baseIP}/feed`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`,
        },
        body: JSON.stringify(payload),
      });

      if (!response.ok) {
        const errorText = await response.text();
        setFeedConfigMessage(errorText || 'Error saving feeding schedule.');
        return;
      }

      const savedFeed = (await response.json()) as FeedConfig;

      setCurrentFeedConfig(savedFeed);
      setPelletCount(savedFeed.rotations?.toString() ?? rotationValue.toString());
      setFeedFrequencyMinutes(savedFeed.interval?.toString() ?? frequencyValue.toString());
      setFeedConfigMessage('Feeding schedule updated successfully!');
    } catch (err) {
      console.error('Error saving feeding schedule', err);
      setFeedConfigMessage('Error saving feeding schedule.');
    } finally {
      setFeedConfigSaving(false);
    }
  };

  const handleLineColorChange = (key: ChartLineColorKey, value: string) => {
    setLineColors((prev) => ({ ...prev, [key]: value }));
    setLineColorMessage(null);
  };

  const handleSaveLineColors = () => {
    saveLineChartColors(lineColors);
    setLineColorMessage('Line colors saved. Open Dashboard to view changes.');
  };

  const handleResetLineColors = () => {
    resetLineChartColors();
    setLineColors({ ...DEFAULT_LINE_COLORS });
    setLineColorMessage('Line colors reset to defaults.');
  };

  const fetchSharedUsers = async (deviceId: number) => {
    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setSharedUsers([]);
      setSharedUsersError(true);
      setSharedUsersMessage('You must be logged in to manage shared access.');
      return;
    }

    setSharedUsersLoading(true);
    setSharedUsersError(false);
    setSharedUsersMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/share/${deviceId}/users`, {
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const text = await response.text();
        setSharedUsers([]);
        setSharedUsersError(true);
        setSharedUsersMessage(text || 'Failed to load shared users.');
        return;
      }

      const data = (await response.json()) as SharedUser[];
      setSharedUsers(Array.isArray(data) ? data : []);
    } catch (err) {
      console.error('Error fetching shared users', err);
      setSharedUsers([]);
      setSharedUsersError(true);
      setSharedUsersMessage('An error occurred while loading shared users.');
    } finally {
      setSharedUsersLoading(false);
    }
  };

  const handleRevokeSharedUser = async (deviceId: number, userId: number) => {
    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setSharedUsersError(true);
      setSharedUsersMessage('You must be logged in to revoke access.');
      return;
    }

    setRevokingUserId(userId);
    setSharedUsersError(false);
    setSharedUsersMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/share/${deviceId}/${userId}`, {
        method: 'DELETE',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        let message = 'Failed to revoke access.';
        try {
          const body = await response.json();
          if (body?.message && typeof body.message === 'string') {
            message = body.message;
          }
        } catch {
          const text = await response.text();
          if (text) {
            message = text;
          }
        }

        setSharedUsersError(true);
        setSharedUsersMessage(message);
        return;
      }

      setSharedUsers((prev) => prev.filter((user) => user.userId !== userId));
      setSharedUsersMessage('Access revoked.');
    } catch (err) {
      console.error('Error revoking shared access', err);
      setSharedUsersError(true);
      setSharedUsersMessage('An error occurred while revoking access.');
    } finally {
      setRevokingUserId(null);
    }
  };

  const fetchPendingInvites = async () => {
    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setPendingInvites([]);
      setPendingInvitesError(true);
      setPendingInvitesMessage('You must be logged in to view pending invites.');
      return;
    }

    setPendingInvitesLoading(true);
    setPendingInvitesError(false);
    setPendingInvitesMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/share/pending`, {
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const text = await response.text();
        setPendingInvites([]);
        setPendingInvitesError(true);
        setPendingInvitesMessage(text || 'Failed to load pending invites.');
        return;
      }

      const data = (await response.json()) as PendingInvite[];
      setPendingInvites(Array.isArray(data) ? data : []);
    } catch (err) {
      console.error('Error fetching pending invites', err);
      setPendingInvites([]);
      setPendingInvitesError(true);
      setPendingInvitesMessage('An error occurred while loading pending invites.');
    } finally {
      setPendingInvitesLoading(false);
    }
  };

  const handleAcceptInvite = async (deviceId: number) => {
    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setPendingInvitesError(true);
      setPendingInvitesMessage('You must be logged in to accept invites.');
      return;
    }

    setPendingInvitesLoading(true);
    setPendingInvitesError(false);
    setPendingInvitesMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/share/${deviceId}`, {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const text = await response.text();
        setPendingInvitesError(true);
        setPendingInvitesMessage(text || 'Failed to accept invite.');
        return;
      }

      setPendingInvites((prev) => prev.filter((invite) => invite.deviceId !== deviceId));
      setPendingInvitesMessage('Invite accepted.');
    } catch (err) {
      console.error('Error accepting invite', err);
      setPendingInvitesError(true);
      setPendingInvitesMessage('An error occurred while accepting the invite.');
    } finally {
      setPendingInvitesLoading(false);
    }
  };

  const handleDeclineInvite = async (deviceId: number) => {
    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setPendingInvitesError(true);
      setPendingInvitesMessage('You must be logged in to decline invites.');
      return;
    }

    setPendingInvitesLoading(true);
    setPendingInvitesError(false);
    setPendingInvitesMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/decline/${deviceId}`, {
        method: 'DELETE',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        const text = await response.text();
        setPendingInvitesError(true);
        setPendingInvitesMessage(text || 'Failed to decline invite.');
        return;
      }

      setPendingInvites((prev) => prev.filter((invite) => invite.deviceId !== deviceId));
      setPendingInvitesMessage('Invite declined.');
    } catch (err) {
      console.error('Error declining invite', err);
      setPendingInvitesError(true);
      setPendingInvitesMessage('An error occurred while declining the invite.');
    } finally {
      setPendingInvitesLoading(false);
    }
  };

  const handleSendShareInvite = async () => {
    if (shareDeviceId === null) {
      setShareMessageIsError(true);
      setShareMessage('Select a tank to share.');
      return;
    }

    const normalizedEmail = shareEmail.trim().toLowerCase();
    if (!normalizedEmail) {
      setShareMessageIsError(true);
      setShareMessage('Enter an email address.');
      return;
    }

    const token = localStorage.getItem('jwtToken');
    if (!token) {
      setShareMessageIsError(true);
      setShareMessage('You must be logged in to share a tank.');
      return;
    }

    setShareLoading(true);
    setShareMessage(null);

    try {
      const response = await fetch(`${baseIP}/device/share/${shareDeviceId}/${encodeURIComponent(normalizedEmail)}`, {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });

      if (!response.ok) {
        let message = 'Failed to send share invite.';
        try {
          const body = await response.json();
          if (body?.message && typeof body.message === 'string') {
            message = body.message;
          }
        } catch {
          const text = await response.text();
          if (text) {
            message = text;
          }
        }

        setShareMessageIsError(true);
        setShareMessage(message);
        return;
      }

      setShareMessageIsError(false);
      setShareMessage('Invite sent successfully.');
      setShareEmail('');
    } catch (err) {
      console.error('Error sending share invite', err);
      setShareMessageIsError(true);
      setShareMessage('An error occurred while sending invite.');
    } finally {
      setShareLoading(false);
    }
  };

  const managedDevice = activeDevices.find((device) => device.deviceId === manageDeviceId) ?? null;
  const tankOwner = sharedUsers.find((user) => user.type === 'Owner') ?? null;
  const revocableSharedUsers = sharedUsers.filter((user) => user.type !== 'Owner');

  return (
    <div className="settings-page">
      <div className="settings-card">
        <h2 className="settings-title">Pair a New Device</h2>
        <p className="settings-subtitle">
          Generate a temporary code to link your tank hardware.
        </p>

        <div className="settings-field">
          <label htmlFor="deviceName" className="settings-label">
            Device Name
          </label>
          <input
            id="deviceName"
            type="text"
            placeholder="Enter device name"
            value={deviceName}
            onChange={(e) => setDeviceName(e.target.value)}
            className="settings-input"
          />
        </div>

        <button
          onClick={handleGenerateCode}
          disabled={loading || (expiresIn !== null && expiresIn > 0)}
          className="settings-button"
        >
          {loading ? 'Generating...' : 'Generate Pairing Code'}
        </button>

        {pairCode && (
          <div className="settings-pair-code-card">
            <p className="settings-pair-code-label">Pairing Code</p>
            <p className="settings-pair-code-value">{pairCode}</p>
          </div>
        )}

        {expiresIn !== null && expiresIn > 0 && (
          <div className="settings-expiry">
            Expires in:{' '}
            <span className="settings-expiry-value">{formatTime(expiresIn)}</span>
          </div>
        )}

        {expiresIn !== null && expiresIn <= 0 && !pairCode && (
          <div className="settings-expired-message">Pairing code expired</div>
        )}

        {error && <div className="settings-error-message">{error}</div>}

        <div className="device-list-card">
          <nav className="tab-navigation">
            <button
              type="button"
              className={`tab-button ${shareView === 'send' ? 'active' : ''}`}
              onClick={() => setShareView('send')}
              disabled={shareLoading || pendingInvitesLoading}
              aria-selected={shareView === 'send'}
              role="tab"
            >
              Send Invite
            </button>
            <button
              type="button"
              className={`tab-button ${shareView === 'pending' ? 'active' : ''}`}
              onClick={() => setShareView('pending')}
              disabled={shareLoading || pendingInvitesLoading}
              aria-selected={shareView === 'pending'}
              role="tab"
            >
              Pending Invites
            </button>
            <button
              type="button"
              className={`tab-button ${shareView === 'manage' ? 'active' : ''}`}
              onClick={() => setShareView('manage')}
              disabled={shareLoading || pendingInvitesLoading || sharedUsersLoading}
              aria-selected={shareView === 'manage'}
              role="tab"
            >
              Manage Access
            </button>
          </nav>

          {shareView === 'send' ? (
            <>
              <h2 className="device-list-title">Share a Tank</h2>
              <p className="settings-subtitle">Invite another user by email to access one of your tanks.</p>

              <div className="settings-field">
                <label htmlFor="shareDevice" className="settings-label">
                  Tank
                </label>
                <select
                  id="shareDevice"
                  className="settings-input"
                  value={shareDeviceId ?? ''}
                  onChange={(e) => {
                    const selected = e.target.value;
                    setShareDeviceId(selected ? Number(selected) : null);
                    setShareMessage(null);
                  }}
                  disabled={activeDevices.length === 0 || shareLoading}
                >
                  <option value="">Select a tank</option>
                  {activeDevices.map((device) => (
                    <option key={device.deviceId} value={device.deviceId}>
                      {device.deviceName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="settings-field">
                <label htmlFor="shareEmail" className="settings-label">
                  User Email
                </label>
                <input
                  id="shareEmail"
                  type="email"
                  placeholder="name@example.com"
                  value={shareEmail}
                  onChange={(e) => {
                    setShareEmail(e.target.value);
                    setShareMessage(null);
                  }}
                  className="settings-input"
                  disabled={shareLoading}
                />
              </div>

              <button
                type="button"
                className="settings-button"
                onClick={handleSendShareInvite}
                disabled={shareLoading || activeDevices.length === 0}
              >
                {shareLoading ? 'Sending...' : 'Send Invite'}
              </button>

              {activeDevices.length === 0 && (
                <div className="settings-expiry">You need an active tank before sharing.</div>
              )}

              {shareMessage && (
                <div className={shareMessageIsError ? 'settings-error-message' : 'settings-expiry'}>{shareMessage}</div>
              )}
            </>
          ) : shareView === 'pending' ? (
            <>
              <h2 className="device-list-title">Pending Invites</h2>
              <p className="settings-subtitle">Review invitations from other tank owners.</p>

              {pendingInvitesLoading && pendingInvites.length === 0 && (
                <div className="settings-expiry">Loading pending invites...</div>
              )}

              {pendingInvitesError && pendingInvitesMessage && (
                <div className="settings-error-message">{pendingInvitesMessage}</div>
              )}

              {!pendingInvitesError && pendingInvitesMessage && (
                <div className="settings-expiry">{pendingInvitesMessage}</div>
              )}

              {pendingInvites.length === 0 && !pendingInvitesLoading ? (
                <div className="settings-expiry">No pending invites right now.</div>
              ) : (
                <ul className="device-list">
                  {pendingInvites.map((invite) => (
                    <li key={invite.deviceId} className="device-list-item">
                      <div className="device-list-main">
                        <span className="device-name">{invite.deviceName}</span>
                        <div className="settings-subtitle">
                          Shared by {invite.ownerName} ({invite.ownerEmail})
                        </div>
                      </div>

                      <div className="device-list-actions">
                        <button
                          type="button"
                          className="device-action-button"
                          onClick={() => handleAcceptInvite(invite.deviceId)}
                          disabled={pendingInvitesLoading}
                        >
                          Accept
                        </button>
                        <button
                          type="button"
                          className="device-action-button device-action-button-secondary"
                          onClick={() => handleDeclineInvite(invite.deviceId)}
                          disabled={pendingInvitesLoading}
                        >
                          Decline
                        </button>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </>
          ) : (
            <>
              <h2 className="device-list-title">Manage Shared Access</h2>
              <p className="settings-subtitle">Review users who can access a tank and revoke their access when needed.</p>

              <div className="settings-field">
                <label htmlFor="manageDevice" className="settings-label">
                  Tank
                </label>
                <select
                  id="manageDevice"
                  className="settings-input"
                  value={manageDeviceId ?? ''}
                  onChange={(e) => {
                    const selected = e.target.value;
                    const nextDeviceId = selected ? Number(selected) : null;
                    setManageDeviceId(nextDeviceId);
                    setSharedUsers([]);
                    setSharedUsersMessage(null);
                    setSharedUsersError(false);
                    if (nextDeviceId !== null) {
                      void fetchSharedUsers(nextDeviceId);
                    }
                  }}
                  disabled={activeDevices.length === 0 || sharedUsersLoading}
                >
                  <option value="">Select a tank</option>
                  {activeDevices.map((device) => (
                    <option key={device.deviceId} value={device.deviceId}>
                      {device.deviceName}
                    </option>
                  ))}
                </select>
              </div>

              <button
                type="button"
                className="settings-button"
                onClick={() => {
                  if (manageDeviceId !== null) {
                    void fetchSharedUsers(manageDeviceId);
                  }
                }}
                disabled={manageDeviceId === null || sharedUsersLoading}
              >
                {sharedUsersLoading ? 'Loading...' : 'Load Shared Users'}
              </button>

              {activeDevices.length === 0 && (
                <div className="settings-expiry">You need an active tank before managing access.</div>
              )}

              {sharedUsersError && sharedUsersMessage && (
                <div className="settings-error-message">{sharedUsersMessage}</div>
              )}

              {!sharedUsersError && sharedUsersMessage && (
                <div className="settings-expiry">{sharedUsersMessage}</div>
              )}

              {managedDevice && (
                <div className="settings-expiry">Managing access for {managedDevice.deviceName}</div>
              )}

              {manageDeviceId === null ? (
                <div className="settings-expiry">Select a tank to view shared users.</div>
              ) : sharedUsersLoading ? (
                <div className="settings-expiry">Loading shared users...</div>
              ) : revocableSharedUsers.length === 0 ? (
                <div className="settings-expiry">No shared users found for this tank.</div>
              ) : (
                <ul className="device-list">
                  {revocableSharedUsers.map((sharedUser) => (
                    <li key={sharedUser.userId} className="device-list-item">
                      <div className="device-list-main">
                        <span className="device-name">{sharedUser.username}</span>
                        <div className="settings-subtitle">
                          {sharedUser.email} ({sharedUser.type})
                        </div>
                      </div>

                      <div className="device-list-actions">
                        <button
                          type="button"
                          className="device-action-button device-confirm-button"
                          onClick={() => {
                            if (manageDeviceId !== null) {
                              void handleRevokeSharedUser(manageDeviceId, sharedUser.userId);
                            }
                          }}
                          disabled={sharedUsersLoading || revokingUserId === sharedUser.userId}
                        >
                          {revokingUserId === sharedUser.userId ? 'Revoking...' : 'Revoke'}
                        </button>
                      </div>
                    </li>
                  ))}
                </ul>
              )}

              {tankOwner && (
                <div className="settings-expiry">
                  Owner: {tankOwner.username} ({tankOwner.email})
                </div>
              )}
            </>
          )}
        </div>

        <div className="device-list-card">
          <h2 className="device-list-title">Feeding Schedule</h2>

          <div className="settings-field">
            <label htmlFor="feedDevice" className="settings-label">
              Tank
            </label>
            <select
              id="feedDevice"
              className="settings-input"
              value={selectedFeedDeviceId ?? ''}
              onChange={(e) => {
                const selected = e.target.value ? Number(e.target.value) : null;
                handleFeedDeviceChange(selected);
              }}
              disabled={activeDevices.length === 0 || feedConfigSaving}
            >
              <option value="">Select a tank</option>
              {activeDevices.map((device) => (
                <option key={device.deviceId} value={device.deviceId}>
                  {device.deviceName}
                </option>
              ))}
            </select>

            {activeDevices.length === 0 && (
              <div className="settings-expiry">
                You must own an active tank to configure a feeding schedule.
              </div>
            )}
          </div>

          {feedConfigLoading && (
            <div className="settings-expiry">Loading feeding schedule...</div>
          )}

          <div className="settings-field">
            <label htmlFor="pelletCount" className="settings-label">
              Rotations
            </label>
            <input
              id="pelletCount"
              type="number"
              min={0}
              step={1}
              value={pelletCount}
              onChange={(e) => setPelletCount(e.target.value)}
              className="settings-input"
              placeholder="e.g., 2"
              disabled={selectedFeedDeviceId === null || feedConfigSaving}
            />
          </div>

          <div className="settings-field">
            <label htmlFor="feedFrequencyMinutes" className="settings-label">
              Feeding Frequency (minutes)
            </label>
            <input
              id="feedFrequencyMinutes"
              type="number"
              min={0}
              step={1}
              value={feedFrequencyMinutes}
              onChange={(e) => setFeedFrequencyMinutes(e.target.value)}
              className="settings-input"
              placeholder="e.g., 180"
              disabled={selectedFeedDeviceId === null || feedConfigSaving}
            />
          </div>

          <button
            type="button"
            className="settings-button"
            onClick={handleConfirmFeedingSchedule}
            disabled={feedConfigSaving || feedConfigLoading || selectedFeedDeviceId === null}
          >
            {feedConfigSaving ? 'Saving...' : 'Confirm Feeding Settings'}
          </button>

          {feedConfigMessage && <div className="settings-expiry">{feedConfigMessage}</div>}
        </div>

        <div className="device-list-card">
          <h2 className="device-list-title">Chart Line Colors</h2>
          <p className="settings-subtitle">Adjust line colors for better accessibility.</p>

          <div className="settings-field">
            <label htmlFor="lineColorPh" className="settings-label">pH Line</label>
            <div className="settings-color-control">
              <span className="settings-line-preview" style={{ backgroundColor: lineColors.ph }} aria-hidden="true" />
              <input
                id="lineColorPh"
                type="color"
                value={lineColors.ph}
                onChange={(e) => handleLineColorChange('ph', e.target.value)}
                className="settings-color-input"
              />
              <span className="settings-color-code">{lineColors.ph.toUpperCase()}</span>
            </div>
          </div>

          <div className="settings-field">
            <label htmlFor="lineColorWater" className="settings-label">Water Clarity Line</label>
            <div className="settings-color-control">
              <span className="settings-line-preview" style={{ backgroundColor: lineColors.water }} aria-hidden="true" />
              <input
                id="lineColorWater"
                type="color"
                value={lineColors.water}
                onChange={(e) => handleLineColorChange('water', e.target.value)}
                className="settings-color-input"
              />
              <span className="settings-color-code">{lineColors.water.toUpperCase()}</span>
            </div>
          </div>

          <div className="settings-field">
            <label htmlFor="lineColorTemp" className="settings-label">Temperature Line</label>
            <div className="settings-color-control">
              <span className="settings-line-preview" style={{ backgroundColor: lineColors.temp }} aria-hidden="true" />
              <input
                id="lineColorTemp"
                type="color"
                value={lineColors.temp}
                onChange={(e) => handleLineColorChange('temp', e.target.value)}
                className="settings-color-input"
              />
              <span className="settings-color-code">{lineColors.temp.toUpperCase()}</span>
            </div>
          </div>

          <div className="settings-field">
            <label htmlFor="lineColorOxygen" className="settings-label">Oxygen Line</label>
            <div className="settings-color-control">
              <span className="settings-line-preview" style={{ backgroundColor: lineColors.oxygen }} aria-hidden="true" />
              <input
                id="lineColorOxygen"
                type="color"
                value={lineColors.oxygen}
                onChange={(e) => handleLineColorChange('oxygen', e.target.value)}
                className="settings-color-input"
              />
              <span className="settings-color-code">{lineColors.oxygen.toUpperCase()}</span>
            </div>
          </div>

          <div className="device-list-actions">
            <button
              type="button"
              className="settings-button"
              onClick={handleSaveLineColors}
            >
              Save Line Colors
            </button>
            <button
              type="button"
              className="device-action-button device-action-button-secondary"
              onClick={handleResetLineColors}
            >
              Reset Defaults
            </button>
          </div>

          {lineColorMessage && <div className="settings-expiry">{lineColorMessage}</div>}
        </div>

        {devices.length > 0 && (
          <div className="device-list-card">
            <h2 className="device-list-title">Your Devices:</h2>
            <ul className="device-list">
              {devices.map((device) => (
                <li key={device.deviceId} className="device-list-item">
                  <div className="device-list-main">
                    {editingDeviceId === device.deviceId ? (
                      <input
                        type="text"
                        value={editDeviceName}
                        onChange={(e) => setEditDeviceName(e.target.value)}
                        className="device-edit-input"
                        aria-label={`Edit name for ${device.deviceName}`}
                      />
                    ) : (
                      <span className="device-name">{device.deviceName}</span>
                    )}
                  </div>

                  <div className="device-list-actions">
                    <span className={device.isActive ? 'device-status-active' : 'device-status-inactive'}>
                      {device.isActive ? 'Active' : 'Inactive'}
                    </span>

                    {editingDeviceId === device.deviceId ? (
                      <>
                        <button
                          type="button"
                          className="device-action-button"
                          onClick={() => handleSaveEditName(device.deviceId)}
                          disabled={actionLoadingDeviceId === device.deviceId}
                        >
                          Save
                        </button>
                        <button
                          type="button"
                          className="device-action-button device-action-button-secondary"
                          onClick={handleCancelEditName}
                          disabled={actionLoadingDeviceId === device.deviceId}
                        >
                          Cancel
                        </button>
                      </>
                    ) : (
                      <button
                        type="button"
                        className="device-action-button device-action-button-secondary"
                        onClick={() => handleStartEditName(device)}
                        disabled={actionLoadingDeviceId === device.deviceId || pendingRemoveDeviceId === device.deviceId}
                      >
                        Edit Name
                      </button>
                    )}

                    {pendingRemoveDeviceId === device.deviceId ? (
                      <>
                        <button
                          type="button"
                          className="device-action-button device-confirm-button"
                          onClick={() => handleRemoveDevice(device.deviceId)}
                          disabled={actionLoadingDeviceId === device.deviceId}
                        >
                          Confirm
                        </button>
                        <button
                          type="button"
                          className="device-action-button device-action-button-secondary"
                          onClick={() => setPendingRemoveDeviceId(null)}
                          disabled={actionLoadingDeviceId === device.deviceId}
                        >
                          Cancel
                        </button>
                      </>
                    ) : (
                      <button
                        type="button"
                        className="device-remove-button"
                        onClick={() => {
                          setError(null);
                          setPendingRemoveDeviceId(device.deviceId);
                        }}
                        disabled={!device.isActive || actionLoadingDeviceId === device.deviceId}
                        aria-label={`Remove ${device.deviceName}`}
                        title="Remove device"
                      >
                        X
                      </button>
                    )}
                  </div>
                </li>
              ))}
            </ul>
          </div>
        )}
      </div>
    </div>
  );
};

export default Settings;