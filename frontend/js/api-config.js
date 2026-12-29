const API_CONFIG = {
  ML_API_URL: "http://127.0.0.1:8000",
  ML_SERVICE_URL: "http://127.0.0.1:8000",
  MAIN_API_URL: (location.protocol === "http:" || location.protocol === "https:") && ["5195","5500","5501","7195"].includes(location.port) ? location.origin : "http://localhost:5195",
  STUDENT_PORT: "5500",
  ADMIN_PORT: "5501",
  TOKEN_KEY: "cb_token",
  USER_KEY: "cb_user",
  ADMIN_TOKEN_KEY: "cb_admin_token",
  ADMIN_USER_KEY: "cb_admin_user",
};

const DEPARTMENTS = [
  { code: "DS", name: "Data Science" },
  { code: "SE", name: "Software Engineering" },
  { code: "BDA", name: "Business Data Analytics" },
  { code: "APC", name: "Applied Computing" },
];

function isAdminPortal() {
  return window.location.port === API_CONFIG.ADMIN_PORT;
}

function enforcePortalPort(expectedPortal) {
  const currentPort = window.location.port;
  if (!currentPort) return;

  if (expectedPortal === "admin" && currentPort !== API_CONFIG.ADMIN_PORT) {
    window.location.href = `http://localhost:${API_CONFIG.ADMIN_PORT}${window.location.pathname}`;
  } else if (expectedPortal === "student" && currentPort !== API_CONFIG.STUDENT_PORT) {
    window.location.href = `http://localhost:${API_CONFIG.STUDENT_PORT}${window.location.pathname}`;
  }
}

function normalizeDeptCode(code) {
  if (!code) return "";
  const upper = String(code).trim().toUpperCase();
  return upper === "APC" ? "APC" : upper;
}

function getAuthToken() {
  const key = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  return sessionStorage.getItem(key) || localStorage.getItem(key);
}

function getAuthUser() {
  const key = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;
  const raw = sessionStorage.getItem(key) || localStorage.getItem(key);
  try {
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

function saveAuthSession(token, userObj = null, rememberMe = true) {
  const tokenKey = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  const userKey = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;

  if(userObj && !isAdminPortal() && userObj.gender) userObj={...userObj,avatar:userObj.gender.toLowerCase()==="female"?"assets/female.jpg":"assets/male.jpg"};
  const storage = rememberMe ? localStorage : sessionStorage;
  const other = rememberMe ? sessionStorage : localStorage;
  other.removeItem(tokenKey); other.removeItem(userKey);
  if (token) storage.setItem(tokenKey, token);
  if (userObj) storage.setItem(userKey, JSON.stringify(userObj));
  if (!isAdminPortal()) {
    other.removeItem("currentUser"); other.removeItem("registeredStudent");
    sessionStorage.removeItem("campus_bazaar_token");
    if (userObj) storage.setItem("currentUser",JSON.stringify(userObj));
  }
}

function clearAuthSession() {
  const tokenKey = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  const userKey = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;

  localStorage.removeItem(tokenKey);
  localStorage.removeItem(userKey);
  sessionStorage.removeItem(tokenKey);
  sessionStorage.removeItem(userKey);
  if (!isAdminPortal()) { sessionStorage.removeItem("campus_bazaar_token"); sessionStorage.removeItem("currentUser"); localStorage.removeItem("currentUser"); }
}

function getAuthHeaders(extraHeaders = {}) {
  const token = getAuthToken();
  return {
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...extraHeaders,
  };
}

async function callMainApi(endpoint, options = {}) {
  const isFormData = options.body instanceof FormData;
  const headers = getAuthHeaders(
    isFormData ? options.headers || {} : { "Content-Type": "application/json", ...(options.headers || {}) }
  );

  const response = await fetch(`${API_CONFIG.MAIN_API_URL}${endpoint}`, {
    ...options,
    headers,
  });

  const payload = await response.json().catch(() => null);
  return { ok: response.ok, status: response.status, payload };
}
