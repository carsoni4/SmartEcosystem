import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ToastContainer, toast } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';
import { setAuthToken } from './utils/authToken';

const baseIP = import.meta.env.VITE_BASE_API;

interface LoginResponse {
  token: string;
}

async function tryLogin(username: string, password: string): Promise<string | null> {
  try {
    const res = await fetch(`${baseIP}/auth/login`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ username, password }),
    });

    if (!res.ok) {
      console.error('Login failed', res.status);
      return null;
    }

    const data: LoginResponse = await res.json();
    return data.token;
  } catch (err) {
    console.error('Error logging in', err);
    return null;
  }
}

const Login: React.FC = () => {
  const navigate = useNavigate();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [loading, setLoading] = useState(false);

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (loading) return;

    if (!username || !password) {
      toast.error('Please enter a username and password');
      return;
    }

    setLoading(true);
    try {
      const token = await tryLogin(username, password);

      if (!token) {
        toast.error('Invalid login credentials');
        return;
      }

      setAuthToken(token);
      toast.success('Login successful!');
      navigate('/', { replace: true });
    } catch (err) {
      console.error(err);
      toast.error('Unexpected error during login');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="login-page">
      <head>
        <title>Login | Fishtank</title>
        <link rel="icon" href="/fishtankicon.png" type="image/png" />
      </head>

      <div className="login-card">
        <h1 className="login-title">Welcome back</h1>
        <p className="login-subtitle">Sign in to view your fishtank dashboard</p>

        <form onSubmit={handleLogin} className="login-form">
          <div className="login-field">
            <label className="login-label">Username</label>
            <input
              type="text"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              className="login-input"
              placeholder="Enter your username"
            />
          </div>

          <div className="login-field">
            <label className="login-label">Password</label>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="login-input"
              placeholder="••••••••"
            />
          </div>

          <button
            type="submit"
            disabled={loading}
            className="login-button"
          >
            {loading ? 'Signing in…' : 'Sign In'}
          </button>
        </form>

        <div className="login-footer">
          <p className="login-footer-text">
            Don’t have an account?{' '}
            <span
              onClick={() => navigate('/signup')}
              className="login-link"
            >
              Sign Up
            </span>
          </p>
        </div>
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

export default Login;