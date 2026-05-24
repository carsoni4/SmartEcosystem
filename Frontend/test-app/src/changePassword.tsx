import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ToastContainer, toast } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';
import type { changePassword } from './utils/types';
import { putJson } from './utils/fetch';
import './styles/changePassword.css';

const baseIP = import.meta.env.VITE_BASE_API;

const ChangePassword: React.FC = () => {
  const navigate = useNavigate();
  const [changePasswordData, setChangePasswordData] = useState<string | null>(null);
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [loading, setLoading] = useState(false);

  const handleChangePassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (loading) return;

    if (!currentPassword || !newPassword || !confirmNewPassword) {
      toast.error('Please fill out all fields');
      return;
    }

    if (newPassword !== confirmNewPassword) {
      toast.error('New passwords do not match');
      return;
    }

    setLoading(true);

    // Build the changePassword object
    const payload: changePassword = {
      oldPassword: currentPassword,
      newPassword: newPassword,
    };

    try {
      const res = await putJson<string>(`${baseIP}/auth/password`, payload);

      if (!res) {
        toast.error('Password change failed');
        return;
      }

      setChangePasswordData(res);
      toast.success(changePasswordData);
      navigate('/dashboard'); // redirect after success
    } catch (err: any) {
      console.error(err);
      toast.error(err?.message || 'Unexpected error during password change');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="change-password-page">
      <div className="change-password-card">
        <h1 className="change-password-title">Change Password</h1>
        <p className="change-password-subtitle">
          Update your account password
        </p>

        <form onSubmit={handleChangePassword} className="change-password-form">
          <div className="change-password-field">
            <label className="change-password-label">Current Password</label>
            <input
              type="password"
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
              className="change-password-input"
              placeholder="••••••••"
            />
          </div>

          <div className="change-password-field">
            <label className="change-password-label">New Password</label>
            <input
              type="password"
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
              className="change-password-input"
              placeholder="••••••••"
            />
          </div>

          <div className="change-password-field">
            <label className="change-password-label">Confirm New Password</label>
            <input
              type="password"
              value={confirmNewPassword}
              onChange={(e) => setConfirmNewPassword(e.target.value)}
              className="change-password-input"
              placeholder="••••••••"
            />
          </div>

          <button
            type="submit"
            disabled={loading}
            className="change-password-button"
          >
            {loading ? 'Updating…' : 'Change Password'}
          </button>
        </form>
      </div>

      <ToastContainer
        position="top-right"
        autoClose={5000}
        newestOnTop
        theme="dark"
      />
    </div>
  );
};

export default ChangePassword;