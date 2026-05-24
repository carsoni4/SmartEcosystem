import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { getTokenPayload } from './utils/jwt';
import { fetchJson } from './utils/fetch';
import type { User } from './utils/types';
import { clearAuthToken } from './utils/authToken';

const baseIP = import.meta.env.VITE_BASE_API;

const Account: React.FC = () => {
  const navigate = useNavigate();
  const [userInfo, setUserInfo] = useState<User | null>(null);
  const [isUploading, setIsUploading] = useState(false);
  const [uploadMessage, setUploadMessage] = useState<{ type: 'success' | 'error'; text: string } | null>(null);
  const token = localStorage.getItem('jwtToken');
  const username = token ? getTokenPayload(token)?.username ?? 'Unknown User' : 'Guest';
  const userId = token ? getTokenPayload(token)?.userId : null;
  const handleResetPassword = () => { navigate('/changePassword');};

  const handleLogout = () => {
    clearAuthToken();
    navigate('/login', { replace: true });
  };

  const fetchUserData = async () => {
     const user = await fetchJson<User>(`${baseIP}/auth/${userId}`, {
      method: "GET",
      headers: {
      "Content-Type": "application/json",
      "Authorization": `Bearer ${token}`
      }
    });

    if(user)
      setUserInfo(user);
  };

  const fileToBase64 = (file: File): Promise<string> => {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => {
        const result = reader.result;
        if (typeof result !== 'string') {
          reject(new Error('Failed to read file'));
          return;
        }

        const split = result.split(',');
        if (split.length < 2 || !split[1]) {
          reject(new Error('Invalid base64 image payload'));
          return;
        }

        resolve(split[1]);
      };
      reader.onerror = () => reject(new Error('Failed to read file'));
      reader.readAsDataURL(file);
    });
  };

  const handleImageUpload = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) return;

    // Validate file type
    const allowedMimeTypes = ['image/jpeg', 'image/png'];
    if (!allowedMimeTypes.includes(file.type)) {
      setUploadMessage({ type: 'error', text: 'Only JPEG and PNG images are supported.' });
      return;
    }

    // Validate file size (max 5MB)
    const maxSizeInBytes = 5 * 1024 * 1024;
    if (file.size > maxSizeInBytes) {
      setUploadMessage({ type: 'error', text: 'Image size must be less than 5MB' });
      return;
    }

    setIsUploading(true);
    setUploadMessage(null);

    try {
      if (!userInfo?.email) {
        setUploadMessage({ type: 'error', text: 'Unable to upload image until account data is loaded.' });
        return;
      }

      const base64String = await fileToBase64(file);

      // Backend LoginDTO marks password as required, so include an empty string to satisfy model binding.
      const response = await fetchJson<string>(`${baseIP}/auth`, {
        method: "PUT",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer ${token}`
        },
        body: JSON.stringify({
          username: username,
          email: userInfo.email,
          password: "",
          userPicture: base64String
        })
      });

      if (!response) {
        setUploadMessage({ type: 'error', text: 'Upload failed (400). Please try a different image format/size.' });
        return;
      }

      setUploadMessage({ type: 'success', text: 'Profile picture updated successfully!' });
      await fetchUserData();

      if (event.target) {
        event.target.value = '';
      }
    } catch (error) {
      setUploadMessage({ type: 'error', text: 'Failed to upload image. Please try again.' });
      console.error('Upload error:', error);
    } finally {
      setIsUploading(false);
    }
  };

  useEffect(() => {
    fetchUserData();
  }, []);

  return (
    <div className="account-page">
      <div className="account-card">
        <h2 className="account-title">{username}'s Account</h2>

        <div className="account-avatar-wrapper">
          <div className="account-avatar-frame">
            <img
              src={userInfo?.userPicture ? 
                `data:image/jpeg;base64,${userInfo.userPicture}`:
                "/blank_user.png" //If a user has not uploaded a picture
              }
              alt="User Icon"
              className="account-avatar"
            />
          </div>
        </div>

        <div className="account-form">
          <div className="account-field">
            <label className="account-label">Username</label>
            <input
              type="text"
              value={username}
              readOnly
              className="account-input"
            />
          </div>

          <div className="account-field">
            <label className="account-label">Email</label>
            <input
              type="email"
              value={userInfo?.email}
              readOnly
              placeholder=""
              className="account-input"
            />
          </div>

          <div className="account-field">
            <label className="account-label">Profile Picture</label>
            <input
              type="file"
              accept="image/jpeg,image/png"
              onChange={handleImageUpload}
              disabled={isUploading}
              className="account-input"
            />
            <p className="account-file-help">Accepted formats: JPEG, PNG (Max 5MB)</p>
          </div>

          {uploadMessage && (
            <div className={`account-message account-message-${uploadMessage.type}`}>
              {uploadMessage.text}
            </div>
          )}
        </div>

        <div className="account-actions">
          <button onClick={handleResetPassword} className="account-resetpassword-button mr-2">
            Reset Password
          </button>
          <button onClick={handleLogout} className="account-logout-button">
            Logout
          </button>
        </div>
      </div>
    </div>
  );
};

export default Account;