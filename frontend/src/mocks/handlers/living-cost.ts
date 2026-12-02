import { http, HttpResponse } from "msw";
import { makeLivingCost } from "../fixtures-living-cost";

export const livingCostHandlers = [http.get("*/api/living-cost", () => HttpResponse.json(makeLivingCost()))];
