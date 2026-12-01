import { NextResponse, type NextRequest } from "next/server";

const PUBLIC_PREFIXES = ["/login", "/daftar","/offline", "/icons/", "/_next/", "/api/"];
const PUBLIC_FILES = new Set(["/manifest.webmanifest", "/sw.js", "/favicon.ico", "/mockServiceWorker.js"]);

export function proxy(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  if (PUBLIC_FILES.has(pathname) || PUBLIC_PREFIXES.some((p) => pathname === p.replace(/\/$/, "") || pathname.startsWith(p))) {
    return NextResponse.next();
  }
  const cookieName = process.env.AUTH_COOKIE_NAME ?? "dp_session";
  if (request.cookies.has(cookieName)) return NextResponse.next();

  const url = request.nextUrl.clone();
  url.pathname = "/login";
  url.search = "";
  if (pathname !== "/") url.searchParams.set("next", pathname + search);
  return NextResponse.redirect(url);
}

export const config = { matcher: ["/((?!_next/static|_next/image).*)"] };
