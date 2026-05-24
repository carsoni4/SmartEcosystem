export interface BackendReading {
    timestamp: string;
    phValue: number;
    turbValue: number;
    tempValue: number;
    oxygenValue: number;
}

export interface Device {
    deviceId: number;
    deviceName: string;
    isActive: boolean;
    createdAt: string;
}

export interface User {
    username: string;
    email: string;
    userPicture: string;
}

export interface changePassword {
    oldPassword: string;
    newPassword: string;
}

export interface Image {
    id: number;
    base64Image: string;
    timestamp: string;
    userId: number;
    detections: number;
}