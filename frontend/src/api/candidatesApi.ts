export interface LoginResponse {
  token: string;
  expiresIn?: number;
}

export interface CandidateItem {
  id: number | string;
  email?: string;
  name?: string;
  fullName?: string;
  dateOfBirth?: string;
  age?: number;
  gender?: string;
  education?: string;
  location?: string;
  createdAt?: string;
  lastLoginAt?: string | null;
}

export interface SearchResponse {
  page: number;
  pageSize: number;
  totalCount: number;
  items: CandidateItem[];
}

export interface SearchParams {
  page: number;
  pageSize: number;
  minAge?: string;
  maxAge?: string;
  gender?: string;
  location?: string;
  education?: string[];
  createdFrom?: string;
  createdTo?: string;
  lastLoginFrom?: string;
  lastLoginTo?: string;
  sortBy?: "createdAt" | "lastLoginAt" | "age";
  sortOrder?: "asc" | "desc";
}

const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5246";

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

export async function loginRequest(email: string, password: string): Promise<LoginResponse> {
  const res = await fetch(`${BASE_URL}/api/auth/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ email, password }),
  });

  if (!res.ok) {
    const text = await res.text();
    throw new ApiError(res.status, text || "Invalid email or password.");
  }

  return res.json();
}

export async function searchCandidates(
  params: SearchParams,
  token: string,
  onUnauthorized: () => void
): Promise<SearchResponse> {
  const qs = new URLSearchParams();
  qs.set("page", String(params.page));
  qs.set("pageSize", String(params.pageSize));

  if (params.minAge) qs.set("minAge", params.minAge);
  if (params.maxAge) qs.set("maxAge", params.maxAge);
  if (params.gender) qs.set("gender", params.gender);
  if (params.location?.trim()) qs.set("location", params.location.trim());
  if (params.education && params.education.length > 0) {
    qs.set("education", params.education.join(","));
  }
  if (params.createdFrom) qs.set("createdFrom", params.createdFrom);
  if (params.createdTo) qs.set("createdTo", params.createdTo);
  if (params.lastLoginFrom) qs.set("lastLoginFrom", params.lastLoginFrom);
  if (params.lastLoginTo) qs.set("lastLoginTo", params.lastLoginTo);
  if (params.sortBy) qs.set("sortBy", params.sortBy);
  if (params.sortOrder) qs.set("sortOrder", params.sortOrder);

  // Aligns with Task 3 (/api/candidates/search); switch to /api/candidates if your controller uses that route
  const res = await fetch(`${BASE_URL}/api/candidates?${qs.toString()}`, {
    headers: { Authorization: `Bearer ${token}` },
  });

  if (res.status === 401) {
    onUnauthorized();
    throw new ApiError(401, "Session expired. Please sign in again.");
  }

  if (!res.ok) {
    const text = await res.text();
    throw new ApiError(res.status, text || `Search failed (${res.status}).`);
  }

  return res.json();
}