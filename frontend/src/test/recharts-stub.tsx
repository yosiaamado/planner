// For tests that exercise form/table behaviour next to a chart: layout-free charts keep jsdom fast.
const Empty = () => null;
const Passthrough = ({ children }: { children?: React.ReactNode }) => <>{children}</>;

export const Area = Empty;
export const Bar = Empty;
export const Line = Empty;
export const Cell = Empty;
export const CartesianGrid = Empty;
export const ReferenceLine = Empty;
export const Tooltip = Empty;
export const XAxis = Empty;
export const YAxis = Empty;
export const AreaChart = Passthrough;
export const BarChart = Passthrough;
export const LineChart = Passthrough;
export const ResponsiveContainer = Passthrough;
