import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ToastContainer, toast } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';

const baseIP = import.meta.env.VITE_BASE_API;

async function trySignup(username: string, password: string, email: string): Promise<boolean> {
  try {
    const res = await fetch(`${baseIP}/auth/createLogin`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ username, password, email}),
    });

    if (!res.ok) {
      const errorText = await res.text();
      console.error('Signup failed:', errorText);
      throw new Error(errorText || 'Signup failed');
    }

    return true;
  } catch (err: any) {
    throw err;
  }
}

const Signup: React.FC = () => {
  const navigate = useNavigate();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [email, setEmail] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [loading, setLoading] = useState(false);

  const handleSignup = async (e: React.FormEvent) => {
    e.preventDefault();
    if (loading) return;

    if (!username || !password || !confirmPassword) {
      toast.error('Please fill out all fields');
      return;
    }

    if (password !== confirmPassword) {
      toast.error('Passwords do not match');
      return;
    }

    setLoading(true);
    try {
      const success = await trySignup(username, password, email);

      if (!success) {
        toast.error('Signup failed');
        return;
      }

      toast.success('Account created! Please log in.');
      navigate('/login');
    } catch (err: any) {
      console.error(err);

      if (err.message) {
        toast.error(err.message);
      } else {
        toast.error('Unexpected error during signup');
      }
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="signup-page">
      <div className="signup-card">
        <h1 className="signup-title">Create an account</h1>
        <p className="signup-subtitle">
          Sign up to start using your fishtank dashboard
        </p>

        <form onSubmit={handleSignup} className="signup-form">
          <div className="signup-field">
            <label className="signup-label">Username</label>
            <input
              type="text"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              className="signup-input"
              placeholder="Enter your username"
            />
          </div>

          <div className="signup-field">
            <label className="signup-label">Email</label>
            <input
              type="text"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="signup-input"
              placeholder="Enter your Email"
            />
          </div>

          <div className="signup-field">
            <label className="signup-label">Password</label>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="signup-input"
              placeholder="••••••••"
            />
          </div>

          <div className="signup-field">
            <label className="signup-label">Confirm Password</label>
            <input
              type="password"
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
              className="signup-input"
              placeholder="••••••••"
            />
          </div>

          <button
            type="submit"
            disabled={loading}
            className="signup-button"
          >
            {loading ? 'Signing up…' : 'Sign Up'}
          </button>
        </form>

        <div className="signup-footer">
          <p className="signup-footer-text">
            Already have an account?{' '}
            <span
              onClick={() => navigate('/login')}
              className="signup-link"
            >
              Sign In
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

export default Signup;